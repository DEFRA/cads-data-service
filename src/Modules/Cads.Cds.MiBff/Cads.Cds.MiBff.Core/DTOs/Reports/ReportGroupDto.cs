using System.Text.Json.Serialization;

namespace Cads.Cds.MiBff.Core.DTOs.Reports;

public class ReportGroupDto
{
    [JsonPropertyName("groupId")]
    public required Guid GroupId { get; set; }

    [JsonPropertyName("groupKey")]
    public required string GroupKey { get; set; }

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("displayOrder")]
    public int DisplayOrder { get; set; }
}