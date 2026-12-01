using Quiz.Api.Game;
using Quiz.Api.DTOs;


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

    [Fact]
    public void GetRanking_NoPlayers_ReturnsEmptyList()
    {
        var session = new GameSession();

        var ranking = session.GetRanking();

        Assert.Empty(ranking);
    }

    [Fact]
    public void GetRanking_PlayerWithZeroPoints_IsIncludedAtTheEnd()
    {
        var session = new GameSession();
        session.Scores["Ala"] = 0;
        session.Scores["Bartek"] = 150;

        var ranking = session.GetRanking();

        Assert.Equal(2, ranking.Count);
        Assert.Equal(new PlayerScore("Ala", 0), ranking[^1]);
    }

    [Fact]
    public void GetRanking_TiedScores_BothPlayersKeepTheirPoints()
    {
        var session = new GameSession();
        session.Scores["Ala"] = 200;
        session.Scores["Bartek"] = 200;
        session.Scores["Adam"] = 50;

        var ranking = session.GetRanking();

        Assert.Equal(new[] { 200, 200, 50 }, ranking.Select(p => p.Points));
        Assert.Contains(new PlayerScore("Ala", 200), ranking);
        Assert.Contains(new PlayerScore("Bartek", 200), ranking);
    }
}