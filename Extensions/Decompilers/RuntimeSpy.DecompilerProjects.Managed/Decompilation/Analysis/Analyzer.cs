// Copyright (C) 2023-2026, RuntimeSpy
//
//  This file is part of RuntimeSpy.
//
//  RuntimeSpy is free software: you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation, either version 3 of the License, or
//  (at your option) any later version.
//
//  RuntimeSpy is distributed in the hope that it will be useful,
//  but WITHOUT ANY WARRANTY, without even the implied warranty of
//  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
//  GNU General Public License for more details.
//
//  You should have received a copy of the GNU General Public License
//  along with RuntimeSpy. If not, see <https://www.gnu.org/licenses/>.
//

using ICSharpCode.Decompiler.Metadata;
using ICSharpCode.Decompiler.TypeSystem;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation.Analysis {
    /// <summary>
    /// Finds out how the types and members of assemblies use each other. It does all its work in one go, so the IDE runs
    /// it in a worker: see <see cref="DecompilerWorker"/>.
    /// </summary>
    /// <remarks>
    /// It reads the metadata and the instructions of methods, without decompiling them. Names are compared first, and
    /// only what has the right one is looked up, which is what takes time.
    /// </remarks>
    sealed class Analyzer {
        /// <summary>
        /// The most items a result has.
        /// </summary>
        public const int MAX_ITEMS = 1000;

        readonly AsmResolver files;
        readonly Dictionary<string, AnalyzedModule> modules = [];
        int version;

        public Analyzer(AsmResolver files) => this.files = files;

        /// <summary>
        /// Analyzes a type or member.
        /// </summary>
        /// <param name="path">The path of its assembly.</param>
        /// <param name="handle">The type or member.</param>
        /// <param name="kind">What to look for. One kind only, or <see cref="AnalysisKind.None"/> to get the type or member itself.</param>
        /// <param name="scope">The paths of the assemblies to search, in order.</param>
        /// <returns>What was found.</returns>
        /// <exception cref="ArgumentException">There is no such type or member.</exception>
        /// <exception cref="BadImageFormatException">The assembly is damaged.</exception>
        public AnalysisResult Analyze(string path, EntityHandle handle, AnalysisKind kind, IEnumerable<string> scope) {
            if (version != files.Version) {
                version = files.Version;
                modules.Clear();        // they may refer to files that were replaced
            }
            AnalyzedModule home = Open(path);
            IEntity target = home.Resolve(handle) ?? throw new ArgumentException("The type or member was not found.", nameof(handle));
            Results results = new();

            switch (kind) {
                case AnalysisKind.None:
                    results.Add(target);
                    break;
                case AnalysisKind.Uses:
                    FindUses(home, target, results);
                    break;
                case AnalysisKind.Overrides:
                    foreach (IMember member in InheritanceHelper.GetBaseMembers((IMember)target, false)) {
                        results.Add(member.MemberDefinition);
                    }
                    break;
                default:
                    foreach (string file in scope.Prepend(path).Distinct()) {
                        AnalyzedModule module;
                        try {
                            module = Open(file);
                        } catch (Exception ex) when (file != path && ex is BadImageFormatException or MetadataFileNotSupportedException) {
                            continue;       // the user can search the others all the same
                        }
                        Search(module, target, kind, results);
                    }
                    break;
            }
            return new AnalysisResult([.. results.Entities.Select(Describe)], results.IsTruncated);
        }

        AnalyzedModule Open(string path) {
            if (!modules.TryGetValue(path, out AnalyzedModule? module)) {
                module = new AnalyzedModule(files.Open(path), files);
                modules.Add(path, module);
            }
            return module;
        }

        static void Search(AnalyzedModule module, IEntity target, AnalysisKind kind, Results results) {
            switch (kind) {
                case AnalysisKind.UsedBy when target is ITypeDefinition type:
                    FindTypeUses(module, type, results);
                    break;
                case AnalysisKind.UsedBy when target is IEvent @event:
                    FindInstructions(module, target, [@event.AddAccessor, @event.RemoveAccessor], _ => true, results);
                    break;
                case AnalysisKind.UsedBy:
                    FindInstructions(module, target, [target as IMember], _ => true, results);
                    break;
                case AnalysisKind.ReadBy when target is IProperty property:
                    FindInstructions(module, target, [property.Getter], _ => true, results);
                    break;
                case AnalysisKind.ReadBy:
                    // Whoever takes the address may do both.
                    FindInstructions(module, target, [target as IMember], x => x is not (ILOpCode.Stfld or ILOpCode.Stsfld), results);
                    break;
                case AnalysisKind.AssignedBy when target is IProperty property:
                    // The constructor sets a property like { get; } = 1 without a setter.
                    FindInstructions(module, target, [property.Setter, FieldBehind(property)],
                        x => x is not (ILOpCode.Ldfld or ILOpCode.Ldsfld or ILOpCode.Ldflda or ILOpCode.Ldsflda), results);
                    break;
                case AnalysisKind.AssignedBy:
                    FindInstructions(module, target, [target as IMember],
                        x => x is ILOpCode.Stfld or ILOpCode.Stsfld or ILOpCode.Ldflda or ILOpCode.Ldsflda, results);
                    break;
                case AnalysisKind.RaisedBy when target is IEvent @event:
                    FindInstructions(module, target, [FieldBehind(@event)], x => x is ILOpCode.Ldfld or ILOpCode.Ldsfld, results);
                    break;
                case AnalysisKind.InstantiatedBy when target is ITypeDefinition type:
                    FindInstantiations(module, type, results);
                    break;
                case AnalysisKind.DerivedTypes or AnalysisKind.ImplementedBy when target is ITypeDefinition type:
                    FindDerivedTypes(module, type, results);
                    break;
                case AnalysisKind.OverriddenBy or AnalysisKind.ImplementedBy when target is IMember member:
                    FindOverrides(module, member, kind == AnalysisKind.ImplementedBy, results);
                    break;
                default:
                    throw new ArgumentException($"{kind} does not work for {AsmClasses.KindOf(target)}.", nameof(kind));
            }
        }

        /// <summary>
        /// Finds the members with an instruction that names one of the targets.
        /// </summary>
        static void FindInstructions(AnalyzedModule module, IEntity analyzed, IMember?[] targets, Func<ILOpCode, bool> isUse, Results results) {
            HashSet<int> tokens = TokensOf(module, targets);
            if (tokens.Count > 0) {
                FindInstructions(module, analyzed, (instruction, token) => tokens.Contains(token) && isUse(instruction), results);
            }
        }

        static void FindInstructions(AnalyzedModule module, IEntity analyzed, Func<ILOpCode, int, bool> isUse, Results results) {
            foreach (MethodDefinitionHandle method in module.Metadata.MethodDefinitions) {
                if (results.IsTruncated) {
                    return;
                }
                bool found = false;
                module.VisitTokens(method, (instruction, token) => !(found = isUse(instruction, token)));
                if (found) {
                    IEntity owner = module.OwnerOf(method);
                    // The accessors of a property use the field behind it.
                    if (analyzed is not (IProperty or IEvent) || KeyOf(owner) != KeyOf(analyzed)) {
                        results.Add(owner);
                    }
                }
            }
        }

        /// <summary>
        /// Collects the tokens that mean one of these members in an assembly.
        /// </summary>
        static HashSet<int> TokensOf(AnalyzedModule module, IMember?[] members) {
            HashSet<int> tokens = [];
            HashSet<(string, int)> keys = [];
            HashSet<string> names = [];
            foreach (IMember member in members.OfType<IMember>()) {
                keys.Add(KeyOf(member));
                names.Add(member.Name);
                if (member.ParentModule!.MetadataFile!.FileName == module.File.FileName) {
                    tokens.Add(MetadataTokens.GetToken(member.MetadataToken));
                }
            }

            foreach (MemberReferenceHandle handle in module.Metadata.MemberReferences) {
                if (names.Contains(module.Metadata.GetString(module.Metadata.GetMemberReference(handle).Name))
                    && module.Resolve(handle) is IEntity entity && keys.Contains(KeyOf(entity))) {
                    tokens.Add(MetadataTokens.GetToken(handle));
                }
            }
            if (tokens.Count > 0) {
                AddMethodSpecifications(module.Metadata, tokens, null);
            }
            return tokens;
        }

        /// <summary>
        /// Adds the tokens for the generic methods among <paramref name="tokens"/> with type arguments.
        /// </summary>
        /// <param name="metadata">The metadata of the assembly.</param>
        /// <param name="tokens">The tokens found so far.</param>
        /// <param name="mentions">If not null, methods with such a type argument are added, too.</param>
        static void AddMethodSpecifications(MetadataReader metadata, HashSet<int> tokens, TypeMentions? mentions) {
            for (int i = 1, count = metadata.GetTableRowCount(TableIndex.MethodSpec); i <= count; i++) {
                MethodSpecificationHandle handle = MetadataTokens.MethodSpecificationHandle(i);
                MethodSpecification method = metadata.GetMethodSpecification(handle);
                if (tokens.Contains(MetadataTokens.GetToken(method.Method)) || (mentions is not null && Try(() => method.DecodeSignature(mentions, null).Contains(true)))) {
                    tokens.Add(MetadataTokens.GetToken(handle));
                }
            }
        }

        /// <summary>
        /// Collects the tokens of a type in an assembly: its definition, and references to it.
        /// </summary>
        static HashSet<int> TokensOf(AnalyzedModule module, ITypeDefinition type) {
            HashSet<int> tokens = [];
            if (type.ParentModule!.MetadataFile!.FileName == module.File.FileName) {
                tokens.Add(MetadataTokens.GetToken(type.MetadataToken));
            }
            foreach (TypeReferenceHandle handle in module.Metadata.TypeReferences) {
                if (module.Metadata.GetString(module.Metadata.GetTypeReference(handle).Name) == type.MetadataName
                    && module.Resolve(handle) is IEntity entity && KeyOf(entity) == KeyOf(type)) {
                    tokens.Add(MetadataTokens.GetToken(handle));
                }
            }
            return tokens;
        }

        /// <summary>
        /// Adds the tokens of constructed types that name one of <paramref name="tokens"/>, such as List&lt;Foo&gt;.
        /// </summary>
        static void AddTypeSpecifications(MetadataReader metadata, HashSet<int> tokens, TypeMentions mentions) {
            List<int> found = [];
            for (int i = 1, count = metadata.GetTableRowCount(TableIndex.TypeSpec); i <= count; i++) {
                TypeSpecificationHandle handle = MetadataTokens.TypeSpecificationHandle(i);
                if (Try(() => metadata.GetTypeSpecification(handle).DecodeSignature(mentions, null))) {
                    found.Add(MetadataTokens.GetToken(handle));
                }
            }
            tokens.UnionWith(found);
        }

        static void FindTypeUses(AnalyzedModule module, ITypeDefinition target, Results results) {
            HashSet<int> tokens = TokensOf(module, target);
            if (tokens.Count == 0) {
                return;
            }
            MetadataReader metadata = module.Metadata;
            TypeMentions mentions = new([.. tokens]);
            AddTypeSpecifications(metadata, tokens, mentions);
            HashSet<int> types = [.. tokens];

            // The members of the type, so that a call of a static method counts.
            TypeDefinitionHandle own = default;
            if (target.ParentModule!.MetadataFile!.FileName == module.File.FileName) {
                own = (TypeDefinitionHandle)target.MetadataToken;
                TypeDefinition definition = metadata.GetTypeDefinition(own);
                tokens.UnionWith(definition.GetMethods().Select(x => MetadataTokens.GetToken(x)));
                tokens.UnionWith(definition.GetFields().Select(x => MetadataTokens.GetToken(x)));
            }
            foreach (MemberReferenceHandle handle in metadata.MemberReferences) {
                if (types.Contains(MetadataTokens.GetToken(metadata.GetMemberReference(handle).Parent))) {
                    tokens.Add(MetadataTokens.GetToken(handle));
                }
            }
            AddMethodSpecifications(metadata, tokens, mentions);

            HashSet<int> attributed = [];
            foreach (CustomAttributeHandle handle in metadata.CustomAttributes) {
                CustomAttribute attribute = metadata.GetCustomAttribute(handle);
                if (tokens.Contains(MetadataTokens.GetToken(attribute.Constructor))) {
                    attributed.Add(MetadataTokens.GetToken(attribute.Parent));
                }
            }

            foreach (TypeDefinitionHandle handle in metadata.TypeDefinitions) {
                if (results.IsTruncated) {
                    return;
                }
                if (handle == own) {
                    continue;       // what a type does with itself is no news
                }
                TypeDefinition type = metadata.GetTypeDefinition(handle);
                bool isGenerated = module.IsGenerated(type.Name) && !type.GetDeclaringType().IsNil;

                if (!isGenerated) {
                    if (attributed.Contains(MetadataTokens.GetToken(handle)) || types.Contains(MetadataTokens.GetToken(type.BaseType))
                        || type.GetInterfaceImplementations().Any(x => types.Contains(MetadataTokens.GetToken(metadata.GetInterfaceImplementation(x).Interface)))
                        || IsConstraint(type.GetGenericParameters())) {
                        results.Add(module.Types.GetDefinition(handle));
                    }
                    foreach (FieldDefinitionHandle field in type.GetFields()) {
                        FieldDefinition definition = metadata.GetFieldDefinition(field);
                        // The property or event is there for the field behind it.
                        if (!module.IsGenerated(definition.Name)
                            && (attributed.Contains(MetadataTokens.GetToken(field)) || Try(() => definition.DecodeSignature(mentions, null)))) {
                            results.Add(module.Types.GetDefinition(field));
                        }
                    }
                    foreach (PropertyDefinitionHandle property in type.GetProperties()) {
                        if (attributed.Contains(MetadataTokens.GetToken(property))
                            || Try(() => mentions.Contains(metadata.GetPropertyDefinition(property).DecodeSignature(mentions, null)))) {
                            results.Add(module.Types.GetDefinition(property));
                        }
                    }
                    foreach (EventDefinitionHandle @event in type.GetEvents()) {
                        if (attributed.Contains(MetadataTokens.GetToken(@event)) || types.Contains(MetadataTokens.GetToken(metadata.GetEventDefinition(@event).Type))) {
                            results.Add(module.Types.GetDefinition(@event));
                        }
                    }
                }

                foreach (MethodDefinitionHandle method in type.GetMethods()) {
                    MethodDefinition definition = metadata.GetMethodDefinition(method);
                    if (attributed.Contains(MetadataTokens.GetToken(method)) || IsConstraint(definition.GetGenericParameters())
                        || Try(() => mentions.Contains(definition.DecodeSignature(mentions, null))) || HasLocal(definition) || HasInstruction(method)) {
                        IEntity owner = module.OwnerOf(method);
                        // A lambda or iterator of the type itself.
                        if (KeyOf(owner) != KeyOf(target) && (owner.DeclaringTypeDefinition is null || KeyOf(owner.DeclaringTypeDefinition) != KeyOf(target))) {
                            results.Add(owner);
                        }
                    }
                }
            }

            bool IsConstraint(GenericParameterHandleCollection parameters) {
                return parameters.Any(x => metadata.GetGenericParameter(x).GetConstraints()
                    .Any(y => types.Contains(MetadataTokens.GetToken(metadata.GetGenericParameterConstraint(y).Type))));
            }

            bool HasLocal(MethodDefinition method) => method.RelativeVirtualAddress > 0 && Try(() => {
                StandaloneSignatureHandle locals = module.File.Reader.GetMethodBody(method.RelativeVirtualAddress).LocalSignature;
                return !locals.IsNil && metadata.GetStandaloneSignature(locals).DecodeLocalSignature(mentions, null).Contains(true);
            });

            bool HasInstruction(MethodDefinitionHandle method) {
                bool found = false;
                module.VisitTokens(method, (_, token) => !(found = tokens.Contains(token)));
                return found;
            }
        }

        static void FindInstantiations(AnalyzedModule module, ITypeDefinition type, Results results) {
            HashSet<int> constructors = TokensOf(module, [.. type.Methods.Where(x => x is { IsConstructor: true, IsStatic: false } && !x.MetadataToken.IsNil)]);
            bool isStruct = type.Kind == TypeKind.Struct;
            HashSet<int> types = [];
            if (isStruct) {
                types = TokensOf(module, type);
                if (types.Count > 0) {
                    // Foo<int>, but not List<Foo>.
                    for (int i = 1, count = module.Metadata.GetTableRowCount(TableIndex.TypeSpec); i <= count; i++) {
                        TypeSpecificationHandle handle = MetadataTokens.TypeSpecificationHandle(i);
                        if (module.Resolve(handle) is IEntity entity && KeyOf(entity) == KeyOf(type)) {
                            types.Add(MetadataTokens.GetToken(handle));
                        }
                    }
                }
            }
            if (constructors.Count + types.Count == 0) {
                return;
            }
            // For a class, "call" is how a constructor calls that of its base class.
            FindInstructions(module, type, (instruction, token) => instruction switch {
                ILOpCode.Newobj => constructors.Contains(token),
                ILOpCode.Call => isStruct && constructors.Contains(token),
                ILOpCode.Initobj => types.Contains(token),
                _ => false
            }, results);
        }

        static void FindDerivedTypes(AnalyzedModule module, ITypeDefinition target, Results results) {
            if (TokensOf(module, target).Count == 0) {
                return;
            }
            foreach (ITypeDefinition type in module.Types.TypeDefinitions) {
                if (results.IsTruncated) {
                    return;
                }
                if (type.DirectBaseTypes.Any(x => x.GetDefinition() is ITypeDefinition definition && KeyOf(definition) == KeyOf(target))) {
                    results.Add(type);
                }
            }
        }

        static void FindOverrides(AnalyzedModule module, IMember target, bool inInterfaces, Results results) {
            MetadataReader metadata = module.Metadata;
            string suffix = "." + target.Name;      // of an explicit implementation
            switch (target) {
                case IProperty:
                    foreach (PropertyDefinitionHandle handle in metadata.PropertyDefinitions) {
                        if (HasName(metadata.GetPropertyDefinition(handle).Name)) {
                            AddIfOverride(module.Types.GetDefinition(handle));
                        }
                    }
                    break;
                case IEvent:
                    foreach (EventDefinitionHandle handle in metadata.EventDefinitions) {
                        if (HasName(metadata.GetEventDefinition(handle).Name)) {
                            AddIfOverride(module.Types.GetDefinition(handle));
                        }
                    }
                    break;
                default:
                    foreach (MethodDefinitionHandle handle in metadata.MethodDefinitions) {
                        MethodDefinition method = metadata.GetMethodDefinition(handle);
                        if (method.Attributes.HasFlag(System.Reflection.MethodAttributes.Virtual) && HasName(method.Name)) {
                            AddIfOverride(module.Types.GetDefinition(handle));
                        }
                    }
                    break;
            }

            bool HasName(StringHandle handle) {
                string name = metadata.GetString(handle);
                return name == target.Name || (inInterfaces && name.EndsWith(suffix, StringComparison.Ordinal));
            }

            void AddIfOverride(IMember member) {
                if (!results.IsTruncated && KeyOf(member) != KeyOf(target)
                    && InheritanceHelper.GetBaseMembers(member, inInterfaces).Concat(member.ExplicitlyImplementedInterfaceMembers)
                        .Any(x => KeyOf(x.MemberDefinition) == KeyOf(target))) {
                    results.Add(member);
                }
            }
        }

        static void FindUses(AnalyzedModule module, IEntity target, Results results) {
            IMethod?[] methods = target switch {
                IProperty property => [property.Getter, property.Setter],
                IEvent @event => [@event.AddAccessor, @event.RemoveAccessor],
                _ => [target as IMethod]
            };
            HashSet<int> seen = [];
            foreach (MethodDefinitionHandle part in methods.OfType<IMethod>().Where(x => !x.MetadataToken.IsNil)
                .SelectMany(x => module.PartsOf((MethodDefinitionHandle)x.MetadataToken))) {
                module.VisitTokens(part, (_, token) => {
                    if (seen.Add(token) && module.Resolve(MetadataTokens.EntityHandle(token)) is IEntity entity) {
                        entity = (entity as IMethod)?.AccessorOwner ?? entity;
                        if (!IsGenerated(entity) && KeyOf(entity) != KeyOf(target)) {
                            results.Add(entity);
                        }
                    }
                    return !results.IsTruncated;
                });
            }
        }

        // Closures, state machines, and the methods and fields the compiler gives names no source code can have.
        static bool IsGenerated(IEntity entity) {
            return entity.Name.StartsWith('<') || (entity.DeclaringTypeDefinition is ITypeDefinition type && IsGenerated(type));
        }

        /// <summary>
        /// Finds the field the compiler made for a property or event without code of its own.
        /// </summary>
        static IField? FieldBehind(IMember member) {
            string name = member is IProperty ? $"<{member.Name}>k__BackingField" : member.Name;
            // The type system may hide it, as it is not in the source code.
            if (member.ParentModule is not MetadataModule module || member.DeclaringTypeDefinition is not ITypeDefinition type) {
                return null;
            }
            MetadataReader metadata = module.MetadataFile.Metadata;
            FieldDefinitionHandle field = metadata.GetTypeDefinition((TypeDefinitionHandle)type.MetadataToken).GetFields()
                .FirstOrDefault(x => metadata.GetString(metadata.GetFieldDefinition(x).Name) == name);
            return field.IsNil ? null : module.GetDefinition(field);
        }

        static (string Path, int Token) KeyOf(IEntity entity) => (entity.ParentModule?.MetadataFile?.FileName ?? "", MetadataTokens.GetToken(entity.MetadataToken));

        static bool Try(Func<bool> decode) {
            try {
                return decode();
            } catch (BadImageFormatException) {
                return false;
            }
        }

        static AnalysisKind AnalysesOf(IEntity entity) {
            switch (entity) {
                case ITypeDefinition type:
                    return AnalysisKind.UsedBy
                        | (type.Kind is TypeKind.Class or TypeKind.Struct or TypeKind.Delegate && type is { IsAbstract: false, IsStatic: false } ? AnalysisKind.InstantiatedBy : 0)
                        | (type.Kind == TypeKind.Interface ? AnalysisKind.ImplementedBy : 0)
                        | (type is { Kind: TypeKind.Class, IsSealed: false } ? AnalysisKind.DerivedTypes : 0);
                case IField field:
                    return field.IsConst ? AnalysisKind.None : AnalysisKind.ReadBy | AnalysisKind.AssignedBy;
                case IProperty property:
                    return (property.CanGet ? AnalysisKind.ReadBy : 0)
                        | (property.CanSet || FieldBehind(property) is not null ? AnalysisKind.AssignedBy : 0)
                        | (property.Getter?.HasBody == true || property.Setter?.HasBody == true ? AnalysisKind.Uses : 0)
                        | InheritanceOf(property);
                case IEvent @event:
                    return AnalysisKind.UsedBy
                        | (FieldBehind(@event) is not null ? AnalysisKind.RaisedBy : @event.AddAccessor?.HasBody == true ? AnalysisKind.Uses : 0)
                        | InheritanceOf(@event);
                case IMethod method:
                    return AnalysisKind.UsedBy | (method.HasBody ? AnalysisKind.Uses : 0) | InheritanceOf(method);
                default:
                    return AnalysisKind.None;
            }
        }

        static AnalysisKind InheritanceOf(IMember member) {
            if (member.DeclaringTypeDefinition?.Kind == TypeKind.Interface) {
                return member.IsVirtual || member.IsAbstract || member.IsOverridable ? AnalysisKind.ImplementedBy : 0;
            }
            return (member.IsOverride ? AnalysisKind.Overrides : 0)
                | (member.IsOverridable && member.DeclaringTypeDefinition?.IsSealed == false ? AnalysisKind.OverriddenBy : 0);
        }

        static AnalyzedItem Describe(IEntity entity) {
            MetadataFile file = entity.ParentModule!.MetadataFile!;
            MetadataReader metadata = file.Metadata;
            ITypeDefinition? outer = entity.DeclaringTypeDefinition;
            AsmItemKind kind = AsmClasses.KindOf(entity);
            EntityHandle shown = kind is AsmItemKind.Constructor or AsmItemKind.EnumMember && outer is not null ? outer.MetadataToken : entity.MetadataToken;
            return new AnalyzedItem(file.FileName, MetadataTokens.GetToken(entity.MetadataToken), MetadataTokens.GetToken(shown), kind, AsmClasses.AccessibilityOf(entity),
                NameOf(), entity.Namespace, outer is null ? null : TypeNameOf(outer), outer is null ? null : AsmClasses.Of(outer), AnalysesOf(entity));

            string NameOf() {
                try {
                    if (entity is ITypeDefinition type) {
                        return AsmSignatures.FormatType(metadata, metadata.GetTypeDefinition((TypeDefinitionHandle)type.MetadataToken));
                    }
                    AsmSignatures signatures = new(metadata, metadata.GetTypeDefinition((TypeDefinitionHandle)outer!.MetadataToken));
                    return entity.MetadataToken.Kind switch {
                        HandleKind.FieldDefinition when kind == AsmItemKind.EnumMember => entity.Name,
                        HandleKind.FieldDefinition => signatures.FormatField(metadata.GetFieldDefinition((FieldDefinitionHandle)entity.MetadataToken)),
                        HandleKind.PropertyDefinition => signatures.FormatProperty(metadata.GetPropertyDefinition((PropertyDefinitionHandle)entity.MetadataToken)),
                        HandleKind.EventDefinition => signatures.FormatEvent(metadata.GetEventDefinition((EventDefinitionHandle)entity.MetadataToken)),
                        _ => signatures.FormatMethod(metadata.GetMethodDefinition((MethodDefinitionHandle)entity.MetadataToken))
                    };
                } catch (BadImageFormatException) {
                    return entity.Name;     // its signature is damaged
                }
            }

            string TypeNameOf(ITypeDefinition type) {
                string name = AsmSignatures.FormatType(metadata, metadata.GetTypeDefinition((TypeDefinitionHandle)type.MetadataToken));
                return type.DeclaringTypeDefinition is ITypeDefinition around ? $"{TypeNameOf(around)}.{name}" : name;
            }
        }

        /// <summary>
        /// Collects what was found, each type or member once.
        /// </summary>
        sealed class Results {
            readonly HashSet<(string, int)> keys = [];

            public List<IEntity> Entities { get; } = [];

            /// <summary>
            /// Whether there was more than fits. There is no point in searching on.
            /// </summary>
            public bool IsTruncated { get; private set; }

            public void Add(IEntity entity) {
                if (entity.MetadataToken.IsNil || entity.ParentModule?.MetadataFile is null || !keys.Add(KeyOf(entity))) {
                    return;
                }
                if (Entities.Count == MAX_ITEMS) {
                    IsTruncated = true;
                } else {
                    Entities.Add(entity);
                }
            }
        }
    }
}
