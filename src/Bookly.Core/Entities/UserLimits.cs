namespace Bookly.Core.Entities;

public static class UserLimits
{
    public const int Email = 254;
    public const int NameMin = 2;
    public const int Name = 40;
    public const int Place = 200;
    public const int Message = 2000;
    public const int MessagesPerMinute = 30;
    public const int OpenFriendRequests = 50;
    public const int Books = 10_000;
    public const int ReportText = 1000;
    public const int ReportsPerDay = 10;
    public const int MessagesInReport = 10;
}
