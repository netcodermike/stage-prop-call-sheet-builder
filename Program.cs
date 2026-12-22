using System.Text.Json;

try
{
    if (args.Length != 1)
        throw new ArgumentException("Pass one path to a JSON input file, such as sample.json.");
    string path = Path.GetFullPath(args[0]);
    using var data = JsonDocument.Parse(File.ReadAllText(path));
    CheckFields(data.RootElement);
    Console.WriteLine(JsonSerializer.Serialize(
        Analyze(data.RootElement),
        new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    return 0;
}
catch (Exception error) when (error is IOException or JsonException or FormatException
                               or ArgumentException or InvalidOperationException
                               or KeyNotFoundException or ArithmeticException)
{
    Console.Error.WriteLine(error.Message);
    return 2;
}

static string RequiredText(JsonElement item, string property)
{
    string? value = item.GetProperty(property).GetString();
    if (string.IsNullOrWhiteSpace(value))
        throw new ArgumentException($"{property} needs a value.");
    return value;
}

static void CheckFields(JsonElement node)
{
    if (node.ValueKind == JsonValueKind.Array)
    {
        foreach (var item in node.EnumerateArray()) CheckFields(item);
    }
    else if (node.ValueKind == JsonValueKind.Object)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in node.EnumerateObject())
        {
            if (!keys.Add(field.Name)) throw new ArgumentException($"Duplicate field: {field.Name}");
            CheckFields(field.Value);
        }
    }
}

static object Analyze(JsonElement input)
{
    var props = new Dictionary<string, string>(StringComparer.Ordinal);
    foreach (var row in input.GetProperty("props").EnumerateArray())
    {
        if (!props.TryAdd(RequiredText(row, "id"), RequiredText(row, "name")))
            throw new ArgumentException("Prop IDs must be unique.");
    }
    var sceneKeys = new HashSet<(int Act, string Scene)>();
    var acts = new SortedDictionary<int, List<CallScene>>();
    var calls = new Dictionary<(int Act, string Prop), List<PropCall>>();
    foreach (var scene in input.GetProperty("scenes").EnumerateArray())
    {
        int act = scene.GetProperty("act").GetInt32();
        string name = RequiredText(scene, "scene");
        int start = scene.GetProperty("startMinute").GetInt32();
        int end = scene.GetProperty("endMinute").GetInt32();
        if (act <= 0 || start < 0 || end > 1440 || end <= start)
            throw new ArgumentException("Acts are positive and intervals must lie between minute 0 and 1440.");
        if (!sceneKeys.Add((act, name)))
            throw new ArgumentException($"Scene {name} is repeated within act {act}.");
        var placements = new List<PropCall>();
        var exact = new HashSet<(string Prop, string Location)>();
        foreach (var row in scene.GetProperty("calls").EnumerateArray())
        {
            string id = RequiredText(row, "prop");
            string location = RequiredText(row, "location");
            string reset = RequiredText(row, "reset");
            if (!props.TryGetValue(id, out string? label))
                throw new ArgumentException($"Unknown prop ID {id}.");
            if (!exact.Add((id, location)))
                throw new ArgumentException($"Duplicate call for {id} at {location} in {name}.");
            var call = new PropCall(id, label, name, location, reset, start, end);
            placements.Add(call);
            if (!calls.TryGetValue((act, id), out var schedule))
                calls[(act, id)] = schedule = new List<PropCall>();
            schedule.Add(call);
        }
        if (!acts.TryGetValue(act, out var actScenes))
            acts[act] = actScenes = new List<CallScene>();
        actScenes.Add(new CallScene(name, start, end, placements.OrderBy(row => row.Location, StringComparer.Ordinal)
            .ThenBy(row => row.Prop, StringComparer.Ordinal).ToArray()));
    }

    var conflictingProps = new SortedSet<string>(StringComparer.Ordinal);
    var conflicts = new List<object>();
    foreach (var entry in calls.OrderBy(row => row.Key.Act).ThenBy(row => row.Key.Prop, StringComparer.Ordinal))
    {
        PropCall[] sorted = entry.Value.OrderBy(row => row.StartMinute).ThenBy(row => row.Scene, StringComparer.Ordinal)
            .ThenBy(row => row.Location, StringComparer.Ordinal).ToArray();
        for (int i = 0; i < sorted.Length; i++)
        {
            var first = sorted[i];
            for (int j = i + 1; j < sorted.Length && sorted[j].StartMinute < first.EndMinute; j++)
            {
                var second = sorted[j];
                if (first.Location == second.Location)
                    continue;
                conflictingProps.Add(first.Prop);
                conflicts.Add(new
                {
                    entry.Key.Act, entry.Key.Prop, FirstScene = first.Scene, FirstLocation = first.Location,
                    SecondScene = second.Scene, SecondLocation = second.Location, StartMinute = second.StartMinute,
                    EndMinute = Math.Min(first.EndMinute, second.EndMinute)
                });
            }
        }
    }
    var callSheet = acts.Select(pair => new
    {
        Act = pair.Key, PropCount = pair.Value.SelectMany(scene => scene.Calls).Select(row => row.Prop).Distinct().Count(),
        Scenes = pair.Value.OrderBy(scene => scene.StartMinute).ThenBy(scene => scene.Scene, StringComparer.Ordinal)
    });
    return new { ConflictingProps = conflictingProps, ActCount = acts.Count, SceneCount = sceneKeys.Count, ConflictCount = conflicts.Count, Conflicts = conflicts,
        CallSheet = callSheet };
}

sealed record CallScene(string Scene, int StartMinute, int EndMinute, PropCall[] Calls);
sealed record PropCall(string Prop, string Name, string Scene, string Location, string Reset, int StartMinute, int EndMinute);
