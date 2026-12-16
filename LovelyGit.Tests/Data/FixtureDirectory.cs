namespace LovelyGit.Tests.Data;

internal static class FixtureDirectory
{
    public static Task MoveAsync(string source, string destination) =>
        MoveAsync(source, destination, Directory.Move);

    internal static async Task MoveAsync(string source, string destination, Action<string, string> move)
    {
        // Retry only the fixture rename if Windows temporarily denies the move.
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                move(source, destination);
                return;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException &&
                OperatingSystem.IsWindows() && attempt < 3 &&
                (error.HResult & 0xffff) is 5 or 32 && Directory.Exists(source) && !Path.Exists(destination))
            {
                await Task.Delay(10 << attempt);
            }
        }
    }
}
