using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using LostInLimbo.LevelEditor.AssetGen.Blender;
using LostInLimbo.LevelEditor.AssetGen.Commands;

// Beginning of the names of Game Studio's programs.
const string gameStudio = "Stride.GameStudio";

Console.OutputEncoding = Encoding.UTF8;
var blender = new BlenderProcess(() => BlenderFinder.Find(Environment.GetEnvironmentVariable(BlenderFinder.PathVariable), BlenderFinder.DefaultPrograms()));
return new AssetGenApp(blender, Console.Out, Directory.GetCurrentDirectory(), IsGameStudioOpen).Run(args);

static bool IsGameStudioOpen() => Process.GetProcesses().Any(process => process.ProcessName.StartsWith(gameStudio, StringComparison.OrdinalIgnoreCase));
