using System.Reflection;
using Terminal.Gui.App;
using Terminal.Gui.Drivers;
using TermRacer.Core;
using TermRacer.Storage;
using TermRacer.Tui;

var version = Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";
var location = DataDirectory.Resolve();
switch (args)
{
    case []:
        break;
    case ["--version" or "-v"]:
        Console.WriteLine($"termracer {version}");
        return 0;
    case ["--help" or "-h"]:
        Console.WriteLine(Usage.For(location.Path));
        return 0;
    default:
        Console.Error.WriteLine($"Unknown option: {string.Join(' ', args)}");
        Console.Error.WriteLine("Try 'termracer --help'.");
        return 2;
}

var home = Environment.GetEnvironmentVariable("HOME") ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
var game = new Game(new FileRecordStore(location.Path, DataDirectory.Describe(location.Path, home)));

Application.MaximumIterationsPerSecond = 60;
using var app = Application.Create().Init(DriverRegistry.Names.ANSI);
if (app.Driver is { } driver)
{
    driver.Force16Colors = false;
}

using var view = new GameView(app, game, $"v{version}");
app.Run(view);
return 0;
