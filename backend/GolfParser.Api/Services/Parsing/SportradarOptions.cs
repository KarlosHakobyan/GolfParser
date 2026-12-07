namespace GolfParser.Api.Services.Parsing;

public class SportradarOptions
{
    public string ApiKey { get; set; } = "";
    public string AccessLevel { get; set; } = "trial";
    public string LanguageCode { get; set; } = "en";
    public string ApiVersion { get; set; } = "v3";
}
