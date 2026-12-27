using Bookly.Contracts;
using Bookly.Core.Entities;

namespace Bookly.Core.UseCases;

/// <summary>Fills dates the user would otherwise have to type when a status changes.</summary>
internal static class ReadingDates
{
    public static void Fill(Book book, ReadingStatus? previousStatus, DateOnly today)
    {
        if (book.Status != previousStatus)
        {
            if (book.Status == ReadingStatus.Reading)
                book.StartedOn ??= today;

            if (book.Status == ReadingStatus.Finished)
                book.FinishedOn ??= today;
        }

        if (book.LentTo is not null)
            book.LentOn ??= today;
    }

    public static DateOnly Today(this TimeProvider time) => DateOnly.FromDateTime(time.GetLocalNow().DateTime);
}
