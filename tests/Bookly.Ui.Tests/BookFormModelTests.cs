using Bookly.Contracts;
using Bookly.Ui.Services;

namespace Bookly.Ui.Tests;

public class BookFormModelTests
{
    private static readonly BookDto Book = new() { Title = "Momo", MetadataSource = "manual", Genres = [Genre.Children, Genre.Fantasy] };

    [Fact]
    public void UntouchedGenres_AreNotSent_SoTheCatalogsCanStillFillThem()
    {
        Assert.Null(BookFormModel.From(Book).ApplyTo(BookInput.From(Book)).Genres);
        Assert.Null(new BookFormModel().ApplyTo(new AddBookManuallyRequest()).Genres);
    }

    [Fact]
    public void ChangedGenres_AreSent_EvenWhenAllAreGone()
    {
        var model = BookFormModel.From(Book);
        model.Genres.Remove(Genre.Children);
        Assert.Equal([Genre.Fantasy], model.ApplyTo(BookInput.From(Book)).Genres);

        model.Genres.Clear();
        Assert.Empty(model.ApplyTo(BookInput.From(Book)).Genres!);
    }
}
