namespace CurrencyWeather.App;

// Reads lines from the keyboard. Small wrapper so Ctrl+C at a prompt does not look like "end of input".
public sealed class ConsoleLineReader : TextReader
{
    public override string? ReadLine()
    {
        var line = Console.In.ReadLine();

        // On a real keyboard, pressing Ctrl+C while typing makes ReadLine return null.
        // Treat that as an empty line so the app keeps running. With piped input, null really means "no more input".
        if (line is null && !Console.IsInputRedirected)
            return "";

        return line;
    }
}
