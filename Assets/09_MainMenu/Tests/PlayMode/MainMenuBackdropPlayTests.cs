using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FlowState.Menu.Tests
{
    public sealed class MainMenuBackdropPlayTests
    {
        const string Scene = "Assets/02_Escenas/MainMenu_FlowState.unity";

        [UnityTest]
        public IEnumerator HolographicMaskUsesProjectArtWithoutReplacingMenuAuthorities()
        {
            yield return SceneManager.LoadSceneAsync(Scene);
            yield return new WaitForSecondsRealtime(3f);

            MainMenuController menu = Object.FindFirstObjectByType<MainMenuController>();
            MenuBackdropMotion backdrop = Object.FindFirstObjectByType<MenuBackdropMotion>();
            Assert.That(menu, Is.Not.Null);
            Assert.That(backdrop, Is.Not.Null);
            Assert.That(backdrop.wall, Is.SameAs(menu.painter.wall));
            Assert.That(backdrop.canMotion, Is.SameAs(menu.motion));
            Assert.That(backdrop.GetComponentsInChildren<Animator>(true), Is.Empty,
                "The simplified backdrop must not contain a physical Maikol character.");

            Material wall = menu.painter.wall.sharedMaterial;
            Assert.That(wall.GetTexture("_BackdropMask"), Is.Not.Null);
            Assert.That(wall.GetTexture("_BackdropGlitch"), Is.Not.Null);
            Assert.That(wall.GetTexture("_BackdropPaint"), Is.Not.Null);
            Assert.That(wall.HasProperty("_BackdropEcho"), Is.False,
                "The removed Maikol image must no longer be part of the wall shader.");
            Assert.That(wall.HasProperty("_BackdropHoloIntensity"), Is.True);
            Assert.That(wall.HasProperty("_BackdropFoilStrength"), Is.True);
            Assert.That(wall.HasProperty("_BackdropFoilDarkness"), Is.True);
            Assert.That(backdrop.foilStrength, Is.GreaterThan(0.5f));

            menu.Navigate(1);
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.That(backdrop.CanImpulse, Is.GreaterThan(0f), "Can rotation must excite the backdrop animation.");
            Assert.That(menu.motion.IsTurning, Is.True, "Backdrop integration must not replace can rotation.");
            yield return new WaitForSecondsRealtime(0.55f);
            Assert.That(menu.painter.IsPainting, Is.True, "Backdrop integration must not stop the spray painter after the can turn.");
        }

        [UnityTest]
        public IEnumerator LogoPaintsItselfAndRepeatsWhileTheMenuStaysUsable()
        {
            yield return SceneManager.LoadSceneAsync(Scene);
            yield return new WaitForSecondsRealtime(0.7f);

            MainMenuController menu = Object.FindFirstObjectByType<MainMenuController>();
            MenuLogoMotion logo = Object.FindFirstObjectByType<MenuLogoMotion>();
            Assert.That(logo, Is.Not.Null);
            Assert.That(logo.IsPlaying, Is.True);
            Assert.That(menu.IsLocked, Is.False, "The logo intro must never hold the menu.");
            foreach (Renderer layer in logo.layers)
                Assert.That(layer.sharedMaterial.renderQueue, Is.LessThan(2900), "The exit dimmer must still cover the logo.");

            float clock = logo.Clock;
            menu.Navigate(1);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(menu.SelectedIndex, Is.EqualTo(1));
            Assert.That(logo.Clock, Is.GreaterThan(clock), "Turning the can must not restart the logo.");

            yield return new WaitForSecondsRealtime(MenuLogoMotion.LockSeconds);
            Assert.That(logo.IsPlaying, Is.False);

            Assert.That(logo.repeatSeconds, Is.EqualTo(15f));
            logo.Evaluate(logo.repeatSeconds - 0.05f);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That(logo.IsPlaying, Is.True, "The logo must repaint itself on a loop.");
        }

        [UnityTest]
        public IEnumerator CanTakesTheRightSideAndForegroundMovesInDepth()
        {
            yield return SceneManager.LoadSceneAsync(Scene);
            MainMenuController menu = Object.FindFirstObjectByType<MainMenuController>();
            // The can comes back to its place once the first word is written.
            float limit = Time.realtimeSinceStartup + 8f;
            while (!menu.IsReady && Time.realtimeSinceStartup < limit)
                yield return null;
            yield return new WaitForSecondsRealtime(menu.motion.returnSeconds + 0.8f);

            Camera camera = Object.FindFirstObjectByType<FlowStateMenuCameraController>().menuCamera;
            float left = 1f, right = 0f;
            // The mesh is not readable at runtime: trace the cylinder around its local Z axis instead.
            foreach (Renderer part in menu.motion.can.GetComponentsInChildren<Renderer>())
                for (float height = -1f; height <= 1f; height += 0.05f)
                    for (int degrees = 0; degrees < 360; degrees += 15)
                    {
                        float angle = degrees * Mathf.Deg2Rad;
                        Vector3 rim = Vector3.Scale(part.localBounds.extents, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), height));
                        Vector3 point = camera.WorldToViewportPoint(part.transform.TransformPoint(part.localBounds.center + rim));
                        if (point.y > 0f)
                        {
                            left = Mathf.Min(left, point.x);
                            right = Mathf.Max(right, point.x);
                        }
                    }
            Assert.That((left + right) * 0.5f, Is.InRange(0.72f, 0.82f), "The can stands where the red writer was.");
            Assert.That(right, Is.LessThan(1f));

            Vector3 can = menu.motion.can.localPosition;
            Vector2 paint = menu.painter.SurfaceOffset;
            Gamepad pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                InputSystem.QueueStateEvent(pad, new GamepadState { rightStick = Vector2.right });
                yield return new WaitForSecondsRealtime(0.6f);
                Assert.That(menu.motion.can.localPosition.x, Is.LessThan(can.x - 0.06f), "The can must slide against the camera.");
                Assert.That(menu.painter.SurfaceOffset.x, Is.LessThan(paint.x - 0.006f), "The option graffiti must move with the scene.");
            }
            finally
            {
                InputSystem.RemoveDevice(pad);
            }
        }

        [UnityTest]
        public IEnumerator PlayTransitionStillReachesGameplayWithLivingBackdrop()
        {
            yield return SceneManager.LoadSceneAsync(Scene);
            yield return new WaitForSecondsRealtime(0.7f);

            MainMenuController menu = Object.FindFirstObjectByType<MainMenuController>();
            Assert.That(menu, Is.Not.Null);
            menu.Confirm();
            float ready = Time.realtimeSinceStartup + 5f;
            while (!menu.transition.IsBusy && Time.realtimeSinceStartup < ready)
                yield return null;
            Assert.That(menu.transition.IsBusy, Is.True);
            string destination = menu.options[0].scenePath;

            // Black, the logo painting itself on the left and the word in the lower right corner.
            yield return new WaitForSecondsRealtime(3f);
            Camera lens = menu.transition.GetComponent<Camera>();
            MenuLogoMotion logo = menu.transition.GetComponentInChildren<MenuLogoMotion>();
            Assert.That(logo, Is.Not.Null, "The loading screen must show the living logo.");
            float clock = logo.Clock;
            Assert.That(clock, Is.GreaterThan(0.5f));
            Assert.That(lens.fieldOfView, Is.EqualTo(38f), "A lens borrowed from the menu makes the logo outgrow its corner.");
            foreach (Renderer layer in logo.layers)
                Assert.That(lens.WorldToViewportPoint(layer.bounds.center).x, Is.LessThan(0.5f), "The logo belongs on the left.");
            TMPro.TextMeshPro word = menu.transition.GetComponentInChildren<TMPro.TextMeshPro>();
            Vector3 corner = lens.WorldToViewportPoint(word.transform.position);
            Assert.That(corner.x, Is.InRange(0.9f, 1f));
            Assert.That(corner.y, Is.InRange(0f, 0.1f));
            float faintest = 1f, strongest = 0f;
            int dots = 0;
            for (float until = Time.realtimeSinceStartup + 2.6f; Time.realtimeSinceStartup < until;)
            {
                faintest = Mathf.Min(faintest, word.alpha);
                strongest = Mathf.Max(strongest, word.alpha);
                dots = Mathf.Max(dots, word.maxVisibleCharacters - 8);
                yield return null;
            }
            Assert.That(logo.Clock, Is.GreaterThan(clock));
            Assert.That(dots, Is.EqualTo(3));
            Assert.That(strongest, Is.GreaterThan(0.95f));
            Assert.That(faintest, Is.LessThan(0.05f), "The word must vanish after its three dots.");

            float timeout = Time.realtimeSinceStartup + 60f;
            while (SceneManager.GetActiveScene().path != destination &&
                   Time.realtimeSinceStartup < timeout)
                yield return null;

            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(destination),
                "The existing paint transition must still reach Gameplay; the wider budget accounts for Editor scene-import variance.");
        }

        [UnityTest]
        public IEnumerator ExitConfirmationDimsTheBackdropAndKeepsThePromptVisible()
        {
            yield return SceneManager.LoadSceneAsync(Scene);
            yield return new WaitForSecondsRealtime(3f);

            MainMenuController menu = Object.FindFirstObjectByType<MainMenuController>();
            menu.Navigate(-1);
            yield return new WaitForSecondsRealtime(2f);
            menu.Confirm();

            Assert.That(menu.exitBackdrop, Is.Not.Null);
            Assert.That(menu.exitBackdrop.activeSelf, Is.True);
            Assert.That(menu.exitTag.gameObject.activeSelf, Is.True);
            Assert.That(menu.exitTag.text, Does.Contain("ÚLTIMA MARCA"));

            menu.Back();
            Assert.That(menu.exitBackdrop.activeSelf, Is.False);
            Assert.That(menu.exitTag.gameObject.activeSelf, Is.False);
        }
    }
}
