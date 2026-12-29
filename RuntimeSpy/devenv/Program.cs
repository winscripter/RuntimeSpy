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

using ClassicUI.Core;
using devenv;
using devenv.Layout;
using devenv.ToolBars;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using RuntimeSpy.Contracts.Application.ToolBars;
using RuntimeSpy.UI.Razor.Iron;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");
builder.RootComponents.RegisterIronComponents();
builder.Services.AddIron();

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddSingleton<IToolBarService>(new ToolBarService());
// Scoped like IronRuntime, which it uses; WebAssembly has one scope, so there is still one service.
builder.Services.AddScoped<devenv.Editor.TextEditorService>();
builder.Services.AddScoped<devenv.Programs.ProgramService>();
builder.Services.AddScoped<devenv.Programs.EnvironmentStore>();
builder.Services.AddSingleton<IScopedClassicUIComponents>(new MainLayout.ScopedClassicUIComponents());
await builder.Build().RunAsync();
