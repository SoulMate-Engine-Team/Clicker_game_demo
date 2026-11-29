using SoulMate;
using SoulMate.Modules;
using ClickerGame;
using Silk.NET.Windowing;

ModuleManager.UseDefaults();
EngineCore.Run(new Clicker(), WindowOptions.Default with
{
	Size = new(800, 600),
	Title = "Clicker",
	WindowBorder = WindowBorder.Fixed
});
