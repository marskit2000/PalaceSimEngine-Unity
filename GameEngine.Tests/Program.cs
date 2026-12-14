using System;

namespace GameEngine.Tests
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            int days = 14;
            int seed = 2026;

            if (args.Length >= 1 && int.TryParse(args[0], out int parsedDays) && parsedDays > 0)
            {
                days = parsedDays;
            }
            if (args.Length >= 2 && int.TryParse(args[1], out int parsedSeed))
            {
                seed = parsedSeed;
            }

            SimulationReport report = SimulationRunner.Run(days, seed);
            Console.WriteLine(SimulationRunner.FormatReport(report));
            return 0;
        }
    }
}
