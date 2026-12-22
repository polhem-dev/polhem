using System.ComponentModel;

namespace Polhem.ObjectCaching.UnitTests
{
    /// <summary>
    /// Tests of how <see cref="CacheNotifyVersionStore"/> bounds the versions of ended sessions.
    /// </summary>
    public class CacheNotifyVersionStoreSessionTests
    {
        private sealed class ManualTimeProvider : TimeProvider
        {
            private long _ticks = 1;
            public override long TimestampFrequency => TimeSpan.TicksPerSecond;
            public override long GetTimestamp() => _ticks;
            public void Advance(TimeSpan by) => _ticks += by.Ticks;
        }

        [Fact]
        [DisplayName("The version of an ended session is kept for the retention and forgotten afterwards")]
        public void SetVersion_SessionKeyPastRetention_IsForgotten()
        {
            var time = new ManualTimeProvider();
            var store = new CacheNotifyVersionStore(time);
            store.SetVersion("SessionInfo:a", 1);

            time.Advance(CacheNotifyVersionStore.SessionRetention);
            store.SetVersion("SessionInfo:b", 1);
            Assert.Equal(1, store.GetVersion("SessionInfo:a"));

            time.Advance(TimeSpan.FromSeconds(1));
            store.SetVersion("SessionInfo:c", 1);
            Assert.Equal(0, store.GetVersion("SessionInfo:a"));
            Assert.Equal(1, store.GetVersion("SessionInfo:b"));
            Assert.Equal(2, store.Count);
        }

        [Fact]
        [DisplayName("The version of any other key is never forgotten")]
        public void SetVersion_OtherKeyPastRetention_IsKept()
        {
            var time = new ManualTimeProvider();
            var store = new CacheNotifyVersionStore(time);
            store.SetVersion("CompanyInfo:c001", 3);

            time.Advance(CacheNotifyVersionStore.SessionRetention * 10);
            store.SetVersion("SessionInfo:a", 1);

            Assert.Equal(3, store.GetVersion("CompanyInfo:c001"));
        }
    }
}
