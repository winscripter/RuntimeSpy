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

using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace RuntimeSpy.UI.Razor.Iron {
    /// <summary>
    /// Sets up the iron.js bindings in Program.cs:
    /// <code>
    /// builder.RootComponents.RegisterIronComponents();
    /// builder.Services.AddIron();
    /// </code>
    /// </summary>
    public static class IronServiceCollectionExtensions {
        /// <summary>
        /// Registers <see cref="IronRuntime"/>.
        /// </summary>
        /// <param name="services">The service collection.</param>
        /// <returns>The same service collection.</returns>
        public static IServiceCollection AddIron(this IServiceCollection services) {
            services.AddScoped<IronRuntime>();
            return services;
        }

        /// <summary>
        /// Registers the component that hosts Razor content inside iron windows, tool windows
        /// and document tabs, so that JS can mount it. Without this, showing Razor content fails.
        /// </summary>
        /// <param name="configuration">The root component configuration, <c>builder.RootComponents</c>.</param>
        public static void RegisterIronComponents(this IJSComponentConfiguration configuration) {
            configuration.RegisterForJavaScript<IronComponentHost>(IronComponentHost.JSIdentifier);
        }
    }
}
