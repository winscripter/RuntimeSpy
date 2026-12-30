<h1 align="center">RuntimeSpy</h1>

<p align="center">
	<img src="media/QuickGlance.png" width="48%">
	<img src="media/decompiling-example.gif" width="48%">
</p>

<hr />

RuntimeSpy is an C#/C++ IDE, reverse engineering tool, and debugger that runs fully client-side in your web-browser. Inspired by ILSpy, dnSpy,
and Visual Studio.

# Features
- Visual Studio-like user interface
- Decompiles to C# and IL
- Colors members in the hierarchy according to their kind and accessibility
- Create GUID, Error Lookup tools
- Windows-inspired windowing &amp; controls
- Docking system
- File explorer
- x86-64 emulator &amp; virtual machine where programs run
- Rubber duck 🐤
- Solution and project system built on top of the Visual Studio SDK
- Help Viewer that can view CHM and HLP files (Compiled Help &amp; WinHelp, respectively)
- Icons from Visual Studio 2017
- Brace matching

# Credits ❤️
- Decompiler engine powered by [ILSpy](https://github.com/icsharpcode/ilspy)
- Code editor powered by [CodeMirror](https://github.com/codemirror/codemirror)
- In-memory file system implemented using [Zio](https://github.com/xoofx/zio)
- Disassembler powered by [Iced](https://github.com/icedland/iced) (x86) and [AsmArm64](https://github.com/xoofx/asmarm64) (ARM64)
- PE parser powered by [PeNet](https://github.com/secana/penet)
- Terminal UI powered by [xterm.js](https://github.com/xtermjs/xterm.js)
- Lots of things would've taken decades to build. [Claude Code](https://claude.ai) helped build components that were impossible for one person.
