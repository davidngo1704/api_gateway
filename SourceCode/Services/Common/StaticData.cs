namespace SourceCode.Services.Common;
public static class StaticData
{
    private static bool IsDebug = false;
    public static string? FolderProject
    {
        get
        {
#if DEBUG
            IsDebug = true;
#endif
            if (IsDebug)
                return @"F:\New\var\lib\ApiGateway";
            else
                return Environment.GetEnvironmentVariable("DOTNET_DATAPATH");
        }
    }
}