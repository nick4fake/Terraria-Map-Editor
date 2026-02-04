using System.ComponentModel;
using TEdit.Configuration;
using TEdit.Terraria;

string? inputPath = null;
string? outputPath = null;
string? nameSuffix = null;
int? keepYMax = null;
(int X1, int Y1, int X2, int Y2)? keepRect = null;

for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--in":
            inputPath = args[++i];
            break;
        case "--out":
            outputPath = args[++i];
            break;
        case "--suffix":
            nameSuffix = args[++i];
            break;
        case "--keep-ymax":
            keepYMax = int.Parse(args[++i]);
            break;
        case "--keep-rect":
            keepRect = (
                int.Parse(args[++i]),
                int.Parse(args[++i]),
                int.Parse(args[++i]),
                int.Parse(args[++i])
            );
            break;
        default:
            Console.Error.WriteLine($"Unknown argument: {args[i]}");
            PrintUsage();
            return 1;
    }
}

if (inputPath is null || outputPath is null)
{
    PrintUsage();
    return 1;
}

if (!File.Exists(inputPath))
{
    Console.Error.WriteLine($"Input file not found: {inputPath}");
    return 1;
}

// touching WorldConfiguration triggers static ctor which loads config files
_ = WorldConfiguration.CompatibleVersion;

var progress = new Progress<ProgressChangedEventArgs>(e =>
    Console.WriteLine($"  [{e.ProgressPercentage}%] {e.UserState}"));

Console.WriteLine($"Loading: {inputPath}");
var (world, error) = World.LoadWorld(inputPath, progress: progress);

if (error is not null)
{
    Console.Error.WriteLine($"Failed to load world: {error.Message}");
    return 1;
}

Console.WriteLine($"World: \"{world.Title}\" ({world.TilesWide}x{world.TilesHigh}), version {world.Version}");

if (nameSuffix is not null)
{
    var oldTitle = world.Title;
    world.Title = oldTitle + " " + nameSuffix;
    Console.WriteLine($"Renamed: \"{oldTitle}\" -> \"{world.Title}\"");
}

Console.WriteLine("Exclusion zones:");
if (keepYMax is not null)
    Console.WriteLine($"  Cloud band: y in [0..{keepYMax}]");
if (keepRect is not null)
    Console.WriteLine($"  Aether rect: ({keepRect.Value.X1},{keepRect.Value.Y1})-({keepRect.Value.X2},{keepRect.Value.Y2})");
if (keepYMax is null && keepRect is null)
    Console.WriteLine("  None (all shimmer will be converted)");

int changed = 0;
int shimmerTotal = 0;

for (int x = 0; x < world.TilesWide; x++)
{
    if (x % 500 == 0)
        Console.WriteLine($"  Processing column {x}/{world.TilesWide}...");

    for (int y = 0; y < world.TilesHigh; y++)
    {
        var tile = world.Tiles[x, y];
        if (tile.LiquidType != LiquidType.Shimmer)
            continue;

        shimmerTotal++;

        if (keepYMax is not null && y <= keepYMax.Value)
            continue;

        if (keepRect is not null)
        {
            var r = keepRect.Value;
            if (x >= r.X1 && x <= r.X2 && y >= r.Y1 && y <= r.Y2)
                continue;
        }

        tile.LiquidType = LiquidType.Water;
        changed++;
    }
}

Console.WriteLine($"Done: {changed} shimmer tiles converted to water (out of {shimmerTotal} total shimmer tiles)");
Console.WriteLine($"Saving: {outputPath}");

World.Save(world, outputPath, progress: progress);

Console.WriteLine("Save complete.");
return 0;

static void PrintUsage()
{
    Console.Error.WriteLine("""
    Usage: shimmerfix --in <world.wld> --out <output.wld> [options]

    Options:
      --suffix <text>            Append suffix to world name (e.g. "Margov")
      --keep-ymax <y>            Keep shimmer for y in [0..y] (cloud lakes)
      --keep-rect <x1 y1 x2 y2> Keep shimmer inside rectangle (aether biome)

    Find rectangle coords in TEdit: hover over top-left and bottom-right
    corners of the area you want to keep, note the tile coordinates.
    """);
}
