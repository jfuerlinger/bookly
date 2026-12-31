using Bookly.Core.Services;

namespace Bookly.Core.Tests.Services;

public class WordFilterTests
{
    [Theory]
    [InlineData("Du Arschloch!")]
    [InlineData("ARSCHLOCH")]
    [InlineData("4rschl0ch")]
    [InlineData("du a r s c h l o c h du")]
    [InlineData("Fick   dich.")]
    [InlineData("Arsch\u200Bloch")]
    public void AbusiveText_IsRejected(string text) => Assert.True(WordFilter.Rejects("Hallo", text));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Hallo Anna, würdest du mir „Schachnovelle“ borgen?")]
    [InlineData("Negerlein")]
    [InlineData("Montenegro, Scunthorpe und Hurentaler Straße 5")]
    [InlineData("Ich bringe dir das Buch um 5 vorbei")]
    [InlineData("I a b c")]
    public void OrdinaryText_Passes(string? text) => Assert.False(WordFilter.Rejects(text));
}
