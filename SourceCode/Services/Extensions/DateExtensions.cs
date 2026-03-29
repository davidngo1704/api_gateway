namespace SourceCode.Services.Extensions;

public static class DateExtensions
{
    public static DateTime ToVnDatetime(this DateTime input)
    {
        return input.AddHours(7);
    }
}
