namespace DMGoTravel.Infrastructure.Integrations;

public sealed class S3MediaOptions
{
    public const string SectionName = "S3Media";

    public string BucketName { get; set; } = string.Empty;

    public string Region { get; set; } = "sa-east-1";

    public string KeyPrefix { get; set; } = "media/";
}
