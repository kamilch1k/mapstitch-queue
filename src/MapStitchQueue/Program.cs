using System.Text.Json;
using MapStitchQueue;

var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
{
    WriteIndented = true
};

if (args.Length >= 2 && args[0] == "--plan")
{
    var failOnRejection = args.Contains("--fail-on-rejection");
    var scenario = await JsonSerializer.DeserializeAsync<StitchScenario>(
        File.OpenRead(ResolvePath(args[1])),
        options);

    if (scenario is null)
    {
        Console.Error.WriteLine("could not read scenario");
        return 2;
    }

    var plan = new StitchQueuePlanner().Plan(scenario);
    Console.WriteLine(JsonSerializer.Serialize(plan, options));
    return failOnRejection && !plan.Acceptable ? 1 : 0;
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.WriteIndented = true);
builder.Services.AddSingleton<StitchQueuePlanner>();

var app = builder.Build();
var openApiPath = ResolvePath("docs/openapi.json");

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapGet("/openapi.json", () => Results.File(openApiPath, "application/json"));
app.MapPost("/api/plan", (StitchScenario scenario, StitchQueuePlanner planner) =>
{
    var plan = planner.Plan(scenario);
    return plan.Acceptable ? Results.Ok(plan) : Results.UnprocessableEntity(plan);
});

app.Run();

return 0;

static string ResolvePath(string path)
{
    if (File.Exists(path))
    {
        return Path.GetFullPath(path);
    }

    var dir = new DirectoryInfo(Environment.CurrentDirectory);
    while (dir is not null)
    {
        var candidate = Path.Combine(dir.FullName, path);
        if (File.Exists(candidate))
        {
            return candidate;
        }
        dir = dir.Parent;
    }

    throw new FileNotFoundException($"Could not resolve {path} from {Environment.CurrentDirectory}", path);
}

public partial class Program;

