using System.Globalization;

namespace TermRacer.Core;

public sealed class Game
{
    public const double KeyGuard = 0.3;

    private readonly FixedStepClock clock = new(RaceSession.Step);
    private readonly IRecordStore store;
    private readonly TimeProvider time;
    private readonly Dictionary<string, Replay> replays = [with(StringComparer.Ordinal)];
    private readonly Dictionary<GameKey, double> pressedAt = [];
    private double screenSince = double.NegativeInfinity;

    public Game()
        : this(Track.Build(Circuits.Gullwing), CarSpec.Default)
    {
    }

    public Game(IRecordStore store, TimeProvider? time = null)
        : this(Track.Build(Circuits.Gullwing), CarSpec.Default, store, time)
    {
    }

    public Game(Track track, CarSpec spec, IRecordStore? store = null, TimeProvider? time = null)
        : this(track, RacingLine.Build(track), spec, store, time)
    {
    }

    public Game(Track track, RacingLine line, CarSpec spec, IRecordStore? store = null, TimeProvider? time = null)
    {
        Track = track;
        Line = line;
        Spec = spec;
        Pace = new SpeedProfile(line, spec);
        this.store = store ?? new MemoryRecordStore();
        this.time = time ?? TimeProvider.System;
        History = new LapHistory(track.Id, this.store.LoadLaps(), this.store.ListReplays());
        Trainer = new AutopilotTrainer(line, spec, this.store.LoadAutopilot());
        Demo = new RaceSession(track, line, spec, RaceMode.Zen, autopilotEngaged: true, Trainer.SafeProfile, record: false);
    }

    public Track Track { get; }

    public RacingLine Line { get; }

    public CarSpec Spec { get; }

    public SpeedProfile Pace { get; }

    public RaceSession Demo { get; }

    public RaceSession? Race { get; private set; }

    public GameScreen Screen { get; private set; }

    public MenuEntry MenuChoice { get; private set; }

    public RaceMode SelectedMode => MenuChoice == MenuEntry.Zen ? RaceMode.Zen : RaceMode.SingleLap;

    public bool ExitRequested { get; private set; }

    public bool Suspended
    {
        get;
        set
        {
            if (value && !field && Screen == GameScreen.Race && Race is { AutopilotEngaged: false } race)
            {
                Pause(race);
            }

            field = value;
        }
    }

    public bool Paused { get; private set; }

    public bool Animating => !Suspended && Screen switch
    {
        GameScreen.Menu => true,
        GameScreen.Race => !Paused,
        GameScreen.Replay => Viewer is { Paused: false, AtEnd: false },
        _ => false,
    };

    public double Clock { get; private set; }

    public GhostChoice GhostChoice { get; private set; }

    public bool GhostVisible => GhostChoice != GhostChoice.Off;

    public bool GuideVisible { get; private set; }

    public string? Notice { get; private set; }

    public LapHistory History { get; }

    public AutopilotTrainer Trainer { get; }

    public string StorageLocation => store.Location;

    public string? StorageProblem => store.Problem;

    public LapRecord? LastRecord { get; private set; }

    public LapRecord? PreviousBest { get; private set; }

    public LapRecord? PreviousOwnBest { get; private set; }

    public IReadOnlyList<LapRecord> ReplayList { get; private set; } = [];

    public int ReplayChoice { get; private set; }

    public ReplayPlayer? Viewer { get; private set; }

    public RaceSession ActiveSession => Race is not null && Screen is GameScreen.Race or GameScreen.Results ? Race : Demo;

    public bool LastLapWasRecord => LastRecord is { } last && (PreviousBest is null || last.Seconds < PreviousBest.Seconds);

    private bool Settled => Clock - screenSince >= KeyGuard;

    public void Press(GameKey key)
    {
        if (key == GameKey.Exit)
        {
            ExitRequested = true;
            return;
        }

        if (Suspended || (!Repeats(key) && !Fresh(key)))
        {
            return;
        }

        Notice = null;
        switch (Screen)
        {
            case GameScreen.Menu:
                PressMenu(key);
                break;
            case GameScreen.Race when Race is { } race:
                PressRace(race, key);
                break;
            case GameScreen.Results when Race is { } race && Settled:
                PressResults(race, key);
                break;
            case GameScreen.Replays:
                PressReplays(key);
                break;
            case GameScreen.Replay when Viewer is { } viewer:
                PressReplay(viewer, key);
                break;
        }
    }

    public void Release(GameKey key)
    {
        if (Screen == GameScreen.Race && Race is not null && ToControl(key) is { } control)
        {
            Race.Release(control);
        }
    }

    public void Advance(double elapsedSeconds)
    {
        if (ExitRequested)
        {
            return;
        }

        Clock += Math.Max(0, elapsedSeconds);
        if (Suspended || Paused)
        {
            clock.Reset();
            return;
        }

        var steps = clock.Advance(elapsedSeconds);
        switch (Screen)
        {
            case GameScreen.Replay:
                Viewer?.Advance(Math.Clamp(elapsedSeconds, 0, 0.25));
                break;
            case GameScreen.Replays:
                break;
            default:
                ActiveSession.Advance(steps);
                break;
        }

        if (Race is not null)
        {
            Collect(Race);
        }

        if (Screen == GameScreen.Race && Race is { IsFinished: true })
        {
            SetScreen(GameScreen.Results);
        }
    }

    public Replay? GhostFor(bool standing, Driver? driver = null)
    {
        foreach (var candidate in History.FastestWithReplay(standing, driver))
        {
            if (Load(candidate.Replay!) is { } replay)
            {
                return replay;
            }
        }

        return null;
    }

    private void PressMenu(GameKey key)
    {
        switch (key)
        {
            case GameKey.Up or GameKey.Left:
                MenuChoice = (MenuEntry)Math.Max(0, (int)MenuChoice - 1);
                break;
            case GameKey.Down or GameKey.Right:
                MenuChoice = (MenuEntry)Math.Min((int)MenuEntry.Replays, (int)MenuChoice + 1);
                break;
            case GameKey.Confirm when Settled:
                if (MenuChoice == MenuEntry.Replays)
                {
                    OpenReplays(0);
                }
                else
                {
                    StartRace(SelectedMode);
                }

                break;
        }
    }

    private void PressRace(RaceSession race, GameKey key)
    {
        switch (key)
        {
            case GameKey.Pause when !Paused:
                Pause(race);
                break;
            case GameKey.Pause or GameKey.Confirm when Paused:
                Paused = false;
                break;
            case GameKey.Restart:
                Collect(race);
                StartRace(race.Mode);
                break;
            case GameKey.Back:
                Collect(race);
                LeaveRace();
                break;
            case GameKey.ToggleGhost:
                CycleGhost();
                break;
            case GameKey.ToggleGuide:
                GuideVisible = !GuideVisible;
                break;
            case GameKey.ToggleAutopilot when !Paused:
                race.ToggleAutopilot();
                break;
            default:
                if (!Paused && ToControl(key) is { } control)
                {
                    race.Press(control);
                }

                break;
        }
    }

    private void PressResults(RaceSession race, GameKey key)
    {
        switch (key)
        {
            case GameKey.Confirm or GameKey.Back:
                LeaveRace();
                break;
            case GameKey.Restart:
                StartRace(race.Mode);
                break;
            case GameKey.Watch when LastRecord is { Replay: not null } record:
                Race = null;
                ReplayChoice = 0;
                Watch(record);
                break;
        }
    }

    private void PressReplays(GameKey key)
    {
        switch (key)
        {
            case GameKey.Up or GameKey.Left:
                ReplayChoice = Math.Max(0, ReplayChoice - 1);
                break;
            case GameKey.Down or GameKey.Right:
                ReplayChoice = Math.Min(Math.Max(0, ReplayList.Count - 1), ReplayChoice + 1);
                break;
            case GameKey.Confirm when Settled && ReplayList.Count > 0:
                Watch(ReplayList[ReplayChoice]);
                break;
            case GameKey.Back:
                SetScreen(GameScreen.Menu);
                break;
        }
    }

    private void PressReplay(ReplayPlayer viewer, GameKey key)
    {
        switch (key)
        {
            case GameKey.Left:
                viewer.Seek(-ReplayPlayer.SeekStep);
                break;
            case GameKey.Right:
                viewer.Seek(ReplayPlayer.SeekStep);
                break;
            case GameKey.Up:
                viewer.Faster();
                break;
            case GameKey.Down:
                viewer.Slower();
                break;
            case GameKey.Pause or GameKey.Confirm when Settled:
                viewer.TogglePause();
                break;
            case GameKey.Restart:
                viewer.Restart();
                break;
            case GameKey.ToggleGhost:
                CycleGhost();
                break;
            case GameKey.Back:
                Viewer = null;
                OpenReplays(ReplayChoice);
                break;
        }
    }

    private bool Fresh(GameKey key)
    {
        var fresh = !pressedAt.TryGetValue(key, out var last) || Clock - last >= KeyGuard;
        pressedAt[key] = Clock;
        return fresh;
    }

    private void Pause(RaceSession race)
    {
        Paused = true;
        race.Controls.Clear();
    }

    private void CycleGhost()
    {
        GhostChoice = GhostChoice switch
        {
            GhostChoice.Fastest when HasOwnGhost() => GhostChoice.Own,
            GhostChoice.Off => GhostChoice.Fastest,
            _ => GhostChoice.Off,
        };
        Race?.SetGhosts(ChosenGhost(true), ChosenGhost(false));
        if (Viewer is { } viewer)
        {
            viewer.Ghost = GhostBeside(viewer.Record, viewer.Replay);
        }
    }

    private bool HasOwnGhost() => Viewer is { } viewer
        ? OwnGhost(viewer.Record.StandingStart) is { } own && own != viewer.Replay
        : OwnGhost(true) is not null || OwnGhost(false) is not null;

    private Replay? OwnGhost(bool standing) =>
        GhostFor(standing, Driver.Manual) is { } own && own != GhostFor(standing) ? own : null;

    private Replay? ChosenGhost(bool standing) =>
        GhostChoice == GhostChoice.Own ? GhostFor(standing, Driver.Manual) : GhostFor(standing);

    private Replay? GhostBeside(LapRecord record, Replay replay) =>
        ChosenGhost(record.StandingStart) is { } ghost && ghost != replay ? ghost : null;

    private void StartRace(RaceMode mode)
    {
        Race = new RaceSession(Track, Line, Spec, mode, profile: Trainer.TrialProfile);
        Race.SetGhosts(ChosenGhost(true), ChosenGhost(false));
        LastRecord = null;
        PreviousBest = null;
        PreviousOwnBest = null;
        clock.Reset();
        SetScreen(GameScreen.Race);
    }

    private void LeaveRace()
    {
        Race = null;
        SetScreen(GameScreen.Menu);
    }

    private void OpenReplays(int choice)
    {
        ReplayList = History.WithReplays();
        ReplayChoice = Math.Clamp(choice, 0, Math.Max(0, ReplayList.Count - 1));
        SetScreen(GameScreen.Replays);
    }

    private void Watch(LapRecord record)
    {
        if (Load(record.Replay!) is not { } replay)
        {
            OpenReplays(ReplayChoice);
            Notice = "That replay file could not be read, so it has been left out of the list.";
            return;
        }

        Viewer = new ReplayPlayer(record, replay, GhostBeside(record, replay));
        SetScreen(GameScreen.Replay);
    }

    private Replay? Load(string name)
    {
        if (replays.TryGetValue(name, out var cached))
        {
            return cached;
        }

        if (store.LoadReplay(name) is { } loaded && loaded.TrackId == Track.Id)
        {
            replays[name] = loaded;
            return loaded;
        }

        History.Forget(name);
        return null;
    }

    private void Collect(RaceSession race)
    {
        foreach (var lap in race.TakeCompletedLaps())
        {
            Record(race, lap);
        }
    }

    private void Record(RaceSession race, CompletedLap lap)
    {
        var previous = History.Best(lap.StandingStart);
        var previousOwn = History.Best(lap.StandingStart, Driver.Manual);
        var recordedAt = time.GetUtcNow();
        var name = ReplayName(recordedAt, lap);
        var record = new LapRecord(recordedAt, Track.Id, lap.Mode, lap.Number, lap.Driver, lap.Seconds, lap.WallHits, lap.OffTrackSeconds, name);
        if (store.SaveReplay(name, record, lap.Replay))
        {
            replays[name] = lap.Replay;
        }
        else
        {
            record = record with { Replay = null };
        }

        store.AppendLap(record);
        History.Add(record);
        foreach (var stale in History.Prune())
        {
            store.DeleteReplay(stale);
            replays.Remove(stale);
        }

        race.SetGhosts(ChosenGhost(true), ChosenGhost(false));
        if (lap.Driver == Driver.Autopilot)
        {
            Trainer.Learn(lap.FaultPoints);
            store.SaveAutopilot(Trainer.Model);
            race.UseAutopilotProfile(Trainer.TrialProfile);
            Demo.UseAutopilotProfile(Trainer.SafeProfile);
        }

        LastRecord = record;
        PreviousBest = previous;
        PreviousOwnBest = previousOwn;
    }

    private string ReplayName(DateTimeOffset recordedAt, CompletedLap lap)
    {
        var mode = lap.Mode == RaceMode.SingleLap ? "single" : "zen";
        var stem = string.Create(CultureInfo.InvariantCulture, $"{recordedAt.UtcDateTime:yyyyMMdd-HHmmssfff}-{mode}-{lap.Number}");
        var name = stem;
        for (var suffix = 2; History.Contains(name); suffix++)
        {
            name = string.Create(CultureInfo.InvariantCulture, $"{stem}-{suffix}");
        }

        return name;
    }

    private void SetScreen(GameScreen screen)
    {
        Screen = screen;
        screenSince = Clock;
        Paused = false;
    }

    private static bool Repeats(GameKey key) => key is GameKey.Up or GameKey.Down or GameKey.Left or GameKey.Right or GameKey.Back;

    private static DriveControl? ToControl(GameKey key) => key switch
    {
        GameKey.Up => DriveControl.Throttle,
        GameKey.Down => DriveControl.Brake,
        GameKey.Left => DriveControl.SteerLeft,
        GameKey.Right => DriveControl.SteerRight,
        _ => null,
    };
}
