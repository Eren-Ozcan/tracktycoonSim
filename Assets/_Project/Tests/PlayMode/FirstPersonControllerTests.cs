using System.Collections;
using NUnit.Framework;
using TrackTycoon.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TrackTycoon.Tests
{
    public class FirstPersonControllerTests
    {
        const string LotSceneName = "Lot";

        readonly InputTestFixture input = new InputTestFixture();
        Keyboard keyboard;
        Mouse mouse;

        [SetUp]
        public void SetUp()
        {
            input.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
        }

        [TearDown]
        public void TearDown()
        {
            input.TearDown();
        }

        [UnityTest]
        public IEnumerator Player_StandsOnGround_AndWalksForward()
        {
            yield return SceneManager.LoadSceneAsync(LotSceneName, LoadSceneMode.Single);
            var player = Object.FindFirstObjectByType<FirstPersonController>();
            Assert.That(player, Is.Not.Null, "The lot scene has no player.");
            var body = player.GetComponent<CharacterController>();

            yield return new WaitForSeconds(0.5f);
            Assert.That(body.isGrounded, Is.True, "The player should rest on the ground.");
            float restingHeight = player.transform.position.y;

            Vector3 start = player.transform.position;
            Vector3 forward = player.transform.forward;
            input.Press(keyboard.wKey);
            yield return new WaitForSeconds(1f);
            input.Release(keyboard.wKey);
            yield return null;

            Vector3 travelled = player.transform.position - start;
            Assert.That(Vector3.Dot(travelled, forward), Is.GreaterThan(2f), "W should walk the player forward.");
            Assert.That(player.transform.position.y, Is.EqualTo(restingHeight).Within(0.05f), "Walking should not change height on flat ground.");
        }

        [UnityTest]
        public IEnumerator MouseMovement_TurnsBody_AndTiltsOnlyCamera()
        {
            yield return SceneManager.LoadSceneAsync(LotSceneName, LoadSceneMode.Single);
            var player = Object.FindFirstObjectByType<FirstPersonController>();
            Assert.That(player, Is.Not.Null, "The lot scene has no player.");
            Transform cameraTransform = player.GetComponentInChildren<Camera>().transform;
            yield return null;

            if (Cursor.lockState != CursorLockMode.Locked)
            {
                Assert.Ignore("The cursor cannot be locked in this run (no focused game view), so look input is not applied.");
            }

            float startYaw = player.transform.eulerAngles.y;
            input.Set(mouse.delta, new Vector2(100f, 50f));
            yield return null;
            input.Set(mouse.delta, Vector2.zero);
            yield return null;

            float yawChange = Mathf.DeltaAngle(startYaw, player.transform.eulerAngles.y);
            float cameraPitch = Mathf.DeltaAngle(0f, cameraTransform.localEulerAngles.x);
            Assert.That(yawChange, Is.GreaterThan(1f), "Moving the mouse right should turn the body right.");
            Assert.That(cameraPitch, Is.LessThan(-1f), "Moving the mouse up should tilt the camera up.");
            Assert.That(Mathf.DeltaAngle(0f, player.transform.eulerAngles.x), Is.EqualTo(0f).Within(0.01f), "The body must not pitch.");
        }
    }
}
