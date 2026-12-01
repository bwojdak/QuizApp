using Quiz.Api.Game;


namespace Quiz.Api.Tests;

public class GameSessionTests
{
    [Fact]
    public void GetRanking_SortsPlayersByScoreDescending()
    {
        var session = new GameSession();
        session.Scores["Ala"] = 123;
        session.Scores["Bartek"] = 1337;
        session.Scores["Adam"] = 12;
        session.Scores["Oskar"] = 456;
        var expected = new[] { "Bartek", "Oskar", "Ala", "Adam" };
        
        var ranking = session.GetRanking();
        var actual = ranking.Select(p => p.Nickname).ToArray();
        
        Assert.Equal(expected, actual);
    }
}