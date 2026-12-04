using System.Text.Json.Serialization;

public class GoDaddyARecord
{
    [JsonPropertyName("data")]
    public string Data { get; set; } = string.Empty;

    [JsonPropertyName("ttl")]
    public int Ttl { get; set; }
}