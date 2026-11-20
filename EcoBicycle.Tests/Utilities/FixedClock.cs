using System;
using EcoBicycle.Utilities;

namespace EcoBicycle.Tests.Utilities
{
    public class FixedClock : IClock
    {
        private readonly DateTime _fixedUtcNow;
        public FixedClock(DateTime fixedUtcNow)
        {
            _fixedUtcNow = fixedUtcNow;
        }
        public DateTime UtcNow => _fixedUtcNow;
    }
}
