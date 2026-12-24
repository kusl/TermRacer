using TermRacer.Core;

namespace TermRacer.Rendering.Tests;

internal static class Fixtures
{
    public static Track Track { get; } = Track.Build(Circuits.Gullwing);

    public static RacingLine Line { get; } = RacingLine.Build(Track);

    public static Game NewGame(IRecordStore? store = null) => new(Track, Line, CarSpec.Default, store);

    public static Game RacingGame()
    {
        var game = NewGame();
        game.Press(GameKey.Confirm);
        game.Press(GameKey.Up);
        game.Advance(2);
        return game;
    }

    public static Game PausedGame()
    {
        var game = RacingGame();
        game.Press(GameKey.Pause);
        return game;
    }

    public static Game LostReplay()
    {
        var store = new MemoryRecordStore();
        var game = NewGame(store);
        Finish(game);
        game = NewGame(store);
        store.DeleteReplay(store.Laps[0].Replay!);
        OpenReplays(game);
        Settle(game);
        game.Press(GameKey.Confirm);
        return game;
    }

    public static Game DrivenByHand(IRecordStore? store = null)
    {
        var game = NewGame(store);
        game.Press(GameKey.Confirm);
        var guide = new Autopilot(Line, new SpeedProfile(Line, CarSpec.Default, 0.7), CarSpec.Default);
        foreach (var key in new[] { GameKey.Up, GameKey.Down, GameKey.Left, GameKey.Right })
        {
            game.Release(key);
        }

        for (var i = 0; i < 120 * 200 && game.Screen == GameScreen.Race; i++)
        {
            var race = game.Race!;
            var wanted = guide.Drive(race.Car, race.Surface, race.Projection, RaceSession.Step);
            Hold(game, GameKey.Up, wanted.Throttle > 0.4);
            Hold(game, GameKey.Down, wanted.Brake > 0.3);
            Hold(game, GameKey.Left, wanted.Steer < race.Car.Steer - 0.03);
            Hold(game, GameKey.Right, wanted.Steer > race.Car.Steer + 0.03);
            game.Advance(RaceSession.Step);
        }

        return game;
    }

    public static Game FinishedGame(IRecordStore? store = null)
    {
        var game = NewGame(store);
        Finish(game);
        return game;
    }

    public static Game BackOnTheMenu()
    {
        var game = FinishedGame();
        Settle(game);
        game.Press(GameKey.Confirm);
        return game;
    }

    public static Game ReplayList()
    {
        var game = BackOnTheMenu();
        OpenReplays(game);
        return game;
    }

    public static Game WatchingReplay()
    {
        var game = ReplayList();
        Settle(game);
        game.Press(GameKey.Confirm);
        game.Advance(0.25);
        return game;
    }

    public static Game ChasingGhost()
    {
        var game = BackOnTheMenu();
        Settle(game);
        game.Press(GameKey.Confirm);
        game.Press(GameKey.Up);
        for (var i = 0; i < 40 && game.Race!.Laps.Phase == RacePhase.Waiting; i++)
        {
            game.Advance(0.25);
        }

        game.Advance(0.25);
        return game;
    }

    public static void OpenReplays(Game game)
    {
        game.Press(GameKey.Down);
        game.Press(GameKey.Down);
        Settle(game);
        game.Press(GameKey.Confirm);
    }

    public static void Settle(Game game) => game.Advance(Game.KeyGuard + 0.05);

    public static string Text(CellBuffer buffer) => string.Join('\n', Enumerable.Range(0, buffer.Height).Select(buffer.RowText));

    private static void Finish(Game game)
    {
        game.Press(GameKey.Confirm);
        game.Press(GameKey.ToggleAutopilot);
        for (var i = 0; i < 2000 && game.Screen != GameScreen.Results; i++)
        {
            game.Advance(0.1);
        }
    }

    private static void Hold(Game game, GameKey key, bool down)
    {
        if (down)
        {
            game.Press(key);
        }
        else
        {
            game.Release(key);
        }
    }
}
