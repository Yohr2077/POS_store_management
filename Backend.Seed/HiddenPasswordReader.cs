namespace Backend.Seed;

public static class HiddenPasswordReader
{
    public static string Read()
    {
        if (Console.IsInputRedirected)
        {
            throw new InvalidOperationException("Password input requires an interactive console.");
        }

        var characters = new char[129];
        var length = 0;
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                var password = new string(characters, 0, length);
                Array.Clear(characters, 0, characters.Length);
                return password;
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (length > 0)
                {
                    characters[--length] = '\0';
                }

                continue;
            }

            if (key.KeyChar != '\0' && length < characters.Length)
            {
                characters[length++] = key.KeyChar;
            }
        }
    }
}
