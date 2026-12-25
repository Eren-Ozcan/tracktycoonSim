#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Net.NetworkInformation;
using NUnit.Framework;
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Player;
using Unity.Netcode;
using Unity.Netcode.Transports.SinglePlayer;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace TrackTycoon.Tests
{
    public class SessionTests : LotTest
    {
        const string ThisComputer = "127.0.0.1";
        const ushort Port = 47771;

        [UnityTest]
        public IEnumerator LotPlayedAlone_IsARoomForOne()
        {
            NetworkManager manager = NetworkManager.Singleton;
            Assert.That(manager.IsHost, Is.True);
            Assert.That(manager.NetworkConfig.NetworkTransport, Is.TypeOf<SinglePlayerTransport>(), "Nobody can knock from outside.");
            Assert.That(session.PlayerCount, Is.EqualTo(1));
            Assert.That(LotPlayer.Local.Builder, Is.EqualTo(builder));
            Assert.That(builder.PlayerNumber, Is.Zero);
            Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            yield return null;
        }

        [UnityTest]
        public IEnumerator ClosingTheRoom_LeavesNothingBehind()
        {
            session.Close();
            yield return null;
            yield return null;
            Assert.That(session.IsRunning, Is.False);
            Assert.That(NetworkManager.Singleton == null, Is.True);
            Assert.That(LotPlayer.Local == null, Is.True);
            Assert.That(Object.FindObjectsByType<LotPlayer>(FindObjectsSortMode.None), Is.Empty);
        }

        [UnityTest]
        public IEnumerator LoadingTheLotAgain_OpensANewRoom()
        {
            NetworkManager old = NetworkManager.Singleton;
            yield return LoadLot();
            Assert.That(old == null, Is.True, "The old room is gone.");
            Assert.That(NetworkManager.Singleton.IsHost, Is.True);
            Assert.That(session.PlayerCount, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<LotPlayer>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ARoom_ListensOnlyWhereItWasToldTo()
        {
            bool ranInBackground = Application.runInBackground;
            SessionRequest.Next = SessionRequest.Room(ThisComputer, Port);
            yield return LoadLot();
            Assert.That(NetworkManager.Singleton.NetworkConfig.NetworkTransport, Is.TypeOf<UnityTransport>());
            Assert.That(session.PlayerCount, Is.EqualTo(1));
            Assert.That(ListenersOnPort(), Is.EqualTo(new[] { ThisComputer }));
            Assert.That(Application.runInBackground, Is.True, "The others would wait for a host who looks at another window.");

            session.Close();
            yield return null;
            yield return null;
            Assert.That(ListenersOnPort(), Is.Empty);
            Assert.That(Application.runInBackground, Is.EqualTo(ranInBackground));
        }

        static string[] ListenersOnPort() => IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners()
            .Where(end => end.Port == Port)
            .Select(end => end.Address.ToString())
            .ToArray();
    }
}
#endif
