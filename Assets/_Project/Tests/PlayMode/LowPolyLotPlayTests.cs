#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Day;
using TrackTycoon.Gameplay.Karts;
using UnityEngine;
using UnityEngine.TestTools;

namespace TrackTycoon.Tests
{
    /// <summary>The dressed-up copy of the lot has to play exactly like the grey one.</summary>
    public class LowPolyLotPlayTests : LotTest
    {
        protected override string ScenePath => "Assets/_Project/Scenes/LowPolyLot.unity";

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator BuildALap_AndKartsDriveIt()
        {
            yield return BuildSmallestLap();
            Assert.That(site.Validate().IsValid, Is.True);
            yield return UseSwitch();
            yield return null;
            Assert.That(day.Phase, Is.EqualTo(DayPhase.Open));
            yield return ServeOneCustomer(kart: 1);
            yield return WaitForSession();
            var fleet = site.GetComponent<KartFleet>();
            Time.captureDeltaTime = 0.1f;
            float deadline = Time.time + 60f;
            while (fleet.IsOpen && fleet.Drivers.Min(driver => driver.Laps) < 2 && Time.time < deadline)
            {
                yield return null;
            }

            Assert.That(fleet.IsOpen && fleet.Drivers.Min(driver => driver.Laps) >= 2, Is.True);
            Assert.That(fleet.Rescues, Is.Zero);
        }
    }
}
#endif
