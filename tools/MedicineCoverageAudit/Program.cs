using System.Text.Json;
using System.Text.Json.Serialization;
using XaiverRotation.Engine;

var settings = new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, PropertyNameCaseInsensitive = true };
settings.Converters.Add(new JsonStringEnumConverter());
try
{
    if (args is ["template"])
    {
        Console.WriteLine(JsonSerializer.Serialize(XaiverMedicineEvidenceReview.Template(), settings));
        return 0;
    }
    if (args is ["review", var path])
    {
        var book = JsonSerializer.Deserialize<XaiverMedicineEvidenceBook>(File.ReadAllText(path), settings)
            ?? throw new InvalidDataException("Missing evidence book.");
        var review = XaiverMedicineEvidenceReview.Evaluate(book);
        Console.WriteLine(JsonSerializer.Serialize(review, settings));
        return review.Fail > 0 ? 2 : review.Unknown > 0 ? 3 : 0;
    }
    Console.Error.WriteLine("Usage: template | review <evidence.json> (read-only; no game inputs)");
    return 64;
}
catch (Exception error) when (error is IOException or JsonException or ArgumentException or InvalidDataException)
{
    Console.Error.WriteLine(error.Message);
    return 65;
}
