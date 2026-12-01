using Quiz.Api.Game;

namespace Quiz.Api.Tests;

public class GameStoreTests
{
    [Fact]
    public void Create_ReturnsGameWithGivenQuizIdAndHost()
    {
        var store = new GameStore();

        var game = store.Create(quizId: 7, hostConnectionId: "host-conn");

        Assert.Equal(7, game.QuizId);
        Assert.Equal("host-conn", game.HostConnectionId);
        Assert.False(game.IsStarted);
    }

    [Fact]
    public void Create_GeneratesSixDigitPin()
    {
        var store = new GameStore();

        var game = store.Create(1, "host");

        Assert.Equal(6, game.Pin.Length);
        Assert.True(game.Pin.All(char.IsDigit));
    }

    [Fact]
    public void Create_ManyGames_AllPinsAreUnique()
    {
        var store = new GameStore();

        var pins = Enumerable.Range(0, 1000)
            .Select(_ => store.Create(1, "host").Pin)
            .ToList();

        Assert.Equal(pins.Count, pins.Distinct().Count());
    }

    [Fact]
    public void Get_ExistingPin_ReturnsSameGame()
    {
        var store = new GameStore();
        var created = store.Create(1, "host");

        var found = store.Get(created.Pin);

        Assert.Same(created, found);
    }

    [Fact]
    public void Get_UnknownPin_ReturnsNull()
    {
        var store = new GameStore();

        var found = store.Get("000000");

        Assert.Null(found);
    }
}
