using System;

namespace GameEngine.Core.Random
{
    /// <summary>
    /// Provides random numbers. Abstracted to allow deterministic seeded runs in unit tests and simulations.
    /// </summary>
    public interface IRandomProvider
    {
        double NextDouble();
        int NextInt(int minInclusive, int maxExclusive);
    }

    public sealed class SystemRandomProvider : IRandomProvider
    {
        private readonly System.Random _random;

        public SystemRandomProvider()
        {
            _random = new System.Random();
        }

        public SystemRandomProvider(int seed)
        {
            _random = new System.Random(seed);
        }

        public double NextDouble() => _random.NextDouble();

        public int NextInt(int minInclusive, int maxExclusive) => _random.Next(minInclusive, maxExclusive);
    }
}
