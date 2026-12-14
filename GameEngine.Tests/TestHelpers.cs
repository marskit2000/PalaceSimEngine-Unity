using System;
using System.IO;
using GameEngine.Core;
using GameEngine.Core.Config;
using GameEngine.Core.Random;
using GameEngine.Core.Time;

namespace GameEngine.Tests
{
    public static class TestHelpers
    {
        public const long BaseUnixTime = 1700000000L;

        public static string ResolveDataDirectory()
        {
            string baseDir = AppContext.BaseDirectory;
            string outputData = Path.Combine(baseDir, "Data");
            if (Directory.Exists(outputData))
            {
                return outputData;
            }

            DirectoryInfo current = new DirectoryInfo(baseDir);
            while (current != null)
            {
                string candidate = Path.Combine(current.FullName, "Data");
                if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, "game_settings.json")))
                {
                    return candidate;
                }
                current = current.Parent;
            }

            throw new DirectoryNotFoundException("Could not locate /Data directory containing game JSON configs.");
        }

        public static SimulationEngine CreateTestEngine(
            out SimulatedTimeProvider time,
            int seed = 42,
            long startUnixTime = BaseUnixTime)
        {
            time = new SimulatedTimeProvider(startUnixTime);
            var random = new SystemRandomProvider(seed);
            GameConfigDatabase config = ConfigLoader.LoadFromDirectory(ResolveDataDirectory());
            return new SimulationEngine(config, null, time, random);
        }
    }
}
