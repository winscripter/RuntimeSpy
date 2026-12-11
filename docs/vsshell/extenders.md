# Extenders APIs
The Visual Studio shell provides get-only properties to many VSShell implementations, such as `VSLangProj.Project. The three properties are:

- `object Extender`
- `object ExtenderNames`
- `string ExtenderCATID`

The `ExtenderCATID` property contains the **category ID**. Every implementation of an extender must have a CATID equal to `ExtenderCATID` so it can be plugged into the implementation.
If the CATID differs, such an implementation is considered incompatible and therefore cannot be set as the `object Extender` instance. Usually, the ExtenderCATID is a GUID string.

`ExtenderNames` is an automation-compatible string array, you can get back its original value using `(string[])ExtenderNames`. This property contains names for all extenders in
the implementation. You can then use the `Extender[*name of the extender as a string*]` indexer to get back the extender instance based on its name.

`object Extender` itself is actually sort of quirky. You shouldn't implement it if you see it. Instead, you'll probably have to implement this method from specific VSLangProj
interfaces: `object get_Extender(string)`. This is the equivalent of the `Extender[string]` indexer.
