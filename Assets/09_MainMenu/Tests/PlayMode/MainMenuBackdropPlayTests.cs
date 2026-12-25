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
            yield return new WaitForSecondsRealtime(0.7f);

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
            yield return new WaitForSecondsRealtime(0.7f);

            MainMenuController menu = Object.FindFirstObjectByType<MainMenuController>();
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
            Assert.That(menu.transition.IsBusy, Is.True);
            Material transitionMaterial = menu.transition.inkPlane.sharedMaterial;
            Assert.That(transitionMaterial.GetTexture("_BackdropMask"), Is.Not.Null,
                "The loading composition must reuse the monumental menu mask.");
            Assert.That(transitionMaterial.GetTexture("_LoadingIconAtlas"), Is.Not.Null,
                "The loading composition must include the animated spray-mask atlas.");
            Assert.That(transitionMaterial.HasProperty("_LoadingMode"), Is.True);
            Assert.That(transitionMaterial.HasProperty("_LoadProgress"), Is.True);
            Assert.That(menu.transition.minimumLoadingSeconds, Is.InRange(10f, 15f),
                "The loading presentation must remain visible long enough to appreciate the animated can.");

            float timeout = Time.realtimeSinceStartup + 30f;
            while (SceneManager.GetActiveScene().path != "Assets/02_Escenas/Gameplay.unity" &&
                   Time.realtimeSinceStartup < timeout)
                yield return null;

            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo("Assets/02_Escenas/Gameplay.unity"),
                "The existing paint transition must still reach Gameplay; the wider budget accounts for Editor scene-import variance.");
        }

        [UnityTest]
        public IEnumerator ExitConfirmationDimsTheBackdropAndKeepsThePromptVisible()
        {
            yield return SceneManager.LoadSceneAsync(Scene);
            yield return new WaitForSecondsRealtime(0.7f);

            MainMenuController menu = Object.FindFirstObjectByType<MainMenuController>();
            menu.Navigate(-1);
            yield return new WaitForSecondsRealtime(1.3f);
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
