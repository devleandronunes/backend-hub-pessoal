using HubPessoal.Application.Schedule;

namespace HubPessoal.UnitTests.Schedule;

public class RoutineNamingTests
{
    [Fact]
    public void NextName_WithALetterAtTheEnd_ReturnsTheNextLetter()
    {
        Assert.Equal("Rotina B", RoutineNaming.NextName("Rotina A", ["Rotina A"]));
    }

    [Fact]
    public void NextName_SkipsLettersAlreadyInUse()
    {
        Assert.Equal("Rotina D", RoutineNaming.NextName("Rotina A", ["Rotina A", "Rotina B", "Rotina C"]));
    }

    [Fact]
    public void NextName_IgnoresCaseWhenCheckingNames()
    {
        Assert.Equal("Rotina C", RoutineNaming.NextName("Rotina A", ["rotina b"]));
    }

    [Fact]
    public void NextName_WithASingleLetter_ReturnsTheNextOne()
    {
        Assert.Equal("B", RoutineNaming.NextName("A", []));
    }

    [Fact]
    public void NextName_AfterTheLastLetter_FallsBackToANumber()
    {
        Assert.Equal("Rotina Z 2", RoutineNaming.NextName("Rotina Z", []));
    }

    [Theory]
    [InlineData("Rotina de verão", "Rotina de verão 2")]
    [InlineData("RotinaA", "RotinaA 2")]
    [InlineData("Rotina", "Rotina 2")]
    public void NextName_WithoutATrailingLetterWord_AppendsANumber(string current, string expected)
    {
        Assert.Equal(expected, RoutineNaming.NextName(current, []));
    }

    [Fact]
    public void NextName_WithTheNumberAlreadyInUse_UsesTheNextNumber()
    {
        Assert.Equal("Rotina de verão 3", RoutineNaming.NextName("Rotina de verão", ["Rotina de verão 2"]));
    }

    [Fact]
    public void NextName_NeverExceedsTheMaximumLength()
    {
        var longName = new string('x', 80);

        var next = RoutineNaming.NextName(longName, []);

        Assert.Equal(80, next.Length);
        Assert.EndsWith(" 2", next);
    }
}
