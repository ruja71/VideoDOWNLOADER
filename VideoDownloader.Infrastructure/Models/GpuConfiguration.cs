using System.Text.Json.Serialization;

namespace VideoDownloader.Infrastructure.Models;

public class GpuConfiguration
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("vendor")]
    public string Vendor { get; set; } = "NVIDIA";

    [JsonPropertyName("gpuName")]
    public string GpuName { get; set; } = "RTX 5060 Ti";

    [JsonPropertyName("vramGB")]
    public int VramGB { get; set; } = 16;

    [JsonPropertyName("encoder")]
    public EncoderConfig Encoder { get; set; } = new();

    [JsonPropertyName("decoder")]
    public DecoderConfig Decoder { get; set; } = new();

    [JsonPropertyName("nvencParams")]
    public NvencParamsConfig NvencParams { get; set; } = new();

    [JsonPropertyName("decodeParams")]
    public DecodeParamsConfig DecodeParams { get; set; } = new();
}

public class EncoderConfig
{
    [JsonPropertyName("h264")]
    public string H264 { get; set; } = "h264_nvenc";

    [JsonPropertyName("h265")]
    public string H265 { get; set; } = "hevc_nvenc";
}

public class DecoderConfig
{
    [JsonPropertyName("method")]
    public string Method { get; set; } = "cuda";

    [JsonPropertyName("h264")]
    public string H264 { get; set; } = "h264_cuvid";

    [JsonPropertyName("h265")]
    public string H265 { get; set; } = "hevc_cuvid";
}

public class NvencParamsConfig
{
    [JsonPropertyName("preset")]
    public string Preset { get; set; } = "p4";

    [JsonPropertyName("tune")]
    public string Tune { get; set; } = "hq";

    [JsonPropertyName("multiPass")]
    public string MultiPass { get; set; } = "fullres";

    [JsonPropertyName("quality")]
    public int Quality { get; set; } = 23;

    [JsonPropertyName("pixFmt")]
    public string PixFmt { get; set; } = "p010";
}

public class DecodeParamsConfig
{
    [JsonPropertyName("hwAccel")]
    public string HwAccel { get; set; } = "cuda";

    [JsonPropertyName("outputFormat")]
    public string OutputFormat { get; set; } = "cuda";
}
