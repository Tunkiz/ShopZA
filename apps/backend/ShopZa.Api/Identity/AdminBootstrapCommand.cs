using ShopZa.Application.Identity;

namespace ShopZa.Api.Identity;

public static class AdminBootstrapCommand
{
    public static async Task RunAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        if (Console.IsInputRedirected || Console.IsOutputRedirected)
            throw new InvalidOperationException("Administrator setup requires an interactive terminal.");

        Console.Write("First name: ");
        var firstName = Console.ReadLine() ?? throw new InvalidOperationException("Input ended.");
        Console.Write("Surname: ");
        var lastName = Console.ReadLine() ?? throw new InvalidOperationException("Input ended.");
        Console.Write("Email: ");
        var email = Console.ReadLine() ?? throw new InvalidOperationException("Input ended.");
        var secret = ReadSecret("One-time setup secret: ");
        var password = ReadSecret("Choose a password: ");
        var confirmation = ReadSecret("Confirm password: ");
        if (password != confirmation)
            throw new InvalidOperationException("Passwords do not match.");

        await using var scope = services.CreateAsyncScope();
        var bootstrap = scope.ServiceProvider.GetRequiredService<IAdminBootstrapService>();
        var recoveryCodes = await bootstrap.CreateAsync(new AdminBootstrapRequest(email, firstName, lastName, password), secret, key =>
        {
            Console.WriteLine("Add this key to your authenticator app. Keep it private:");
            Console.WriteLine(key);
            return Task.FromResult(ReadSecret("Authenticator code: "));
        }, cancellationToken);
        Console.WriteLine("The initial administrator was created with two-step sign-in.");
        Console.WriteLine("Store these one-time recovery codes somewhere safe; each can be used once:");
        foreach (var recoveryCode in recoveryCodes) Console.WriteLine(recoveryCode);
    }

    private static string ReadSecret(string prompt)
    {
        Console.Write(prompt);
        var characters = new List<char>();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
                break;
            if (key.Key == ConsoleKey.Backspace)
            {
                if (characters.Count > 0) characters.RemoveAt(characters.Count - 1);
            }
            else if (!char.IsControl(key.KeyChar))
                characters.Add(key.KeyChar);
        }
        Console.WriteLine();
        return new string(characters.ToArray());
    }
}
