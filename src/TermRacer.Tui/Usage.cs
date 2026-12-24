namespace TermRacer.Tui;

internal static class Usage
{
    public static string For(string dataFolder) => $"""
        TermRacer: top-down racing in the terminal

        Usage: termracer [--help | --version]

        Racing
          Up or W             throttle
          Down or S           brake, reverse when stopped
          Left Right or A D   steer
          Tab                 hand the car to the autopilot, or take it back
          P                   pause or resume
          R                   restart
          G                   ghost: fastest lap, your best lap, off
          L                   racing line: green is flat out, red means brake
          Backspace           back to the menu
          Esc                 quit immediately

        After a lap: R races again, V watches its replay, Enter goes to the menu.
        In a replay: Left Right seek, Up Down change speed, Enter pauses, R starts over.

        Laps, replays and autopilot training are saved in
          {dataFolder}
        Set TERMRACER_DATA_DIR to use another folder.
        """;
}
