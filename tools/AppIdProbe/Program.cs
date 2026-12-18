using System;
using System.Diagnostics;
using SAM.API;

internal static class Probe
{
    private static void Main(string[] args)
    {
        var watch = Stopwatch.StartNew();
        Client first = null;
        foreach (string text in args)
        {
            uint appId = uint.Parse(text);
            long t0 = watch.ElapsedMilliseconds;
            try
            {
                Client client = first == null ? new Client() : new Client();
                client.Initialize(appId);
                long t1 = watch.ElapsedMilliseconds;
                Console.WriteLine($"appid={appId} GetAppId={client.SteamUtils.GetAppId()} init={t1 - t0}ms");
                if (first == null)
                {
                    first = client;
                }
            }
            catch (Exception error)
            {
                Console.WriteLine($"appid={appId} FAILED {error.GetType().Name}: {error.Message}");
            }
        }
    }
}
