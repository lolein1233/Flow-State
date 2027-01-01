using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
namespace FlowState.Menu.Tests
{
    public sealed class MainMenuPlayTests
    {
        const string Scene="Assets/02_Escenas/MainMenu_FlowState.unity";
        MainMenuController menu;
        Gamepad gamepad;
        Keyboard keyboard;
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync(Scene);
            menu=Object.FindFirstObjectByType<MainMenuController>();Assert.That(menu,Is.Not.Null);
            yield return Ready();
        }
        IEnumerator Ready()
        {
            float limit=Time.realtimeSinceStartup+6;
            while(!menu.IsReady&&Time.realtimeSinceStartup<limit)yield return null;
            Assert.That(menu.IsReady,Is.True);
        }
        // It leaves its place in the foreground, follows the letters it paints and goes back.
        [UnityTest] public IEnumerator TheCanFliesToTheWallToWriteTheOptionAndComesBack()
        {
            yield return new WaitForSecondsRealtime(1f);
            Camera camera=menu.motion.cameraController.menuCamera;
            Vector3 scale=menu.motion.can.localScale;
            float farthest=0;int painted=0;
            menu.Navigate(1);
            float limit=Time.realtimeSinceStartup+6;
            while(!menu.IsReady&&Time.realtimeSinceStartup<limit)
            {
                yield return new WaitForEndOfFrame();
                if(!menu.painter.IsPainting)continue;
                painted++;
                farthest=Mathf.Max(farthest,Mathf.Abs(camera.WorldToViewportPoint(menu.motion.nozzle.position).x-camera.WorldToViewportPoint(menu.painter.SprayTarget).x));
            }
            Assert.That(painted,Is.GreaterThan(5));
            Assert.That(farthest,Is.LessThan(.12f),"The nozzle follows the letters while they are painted");
            yield return new WaitForSecondsRealtime(menu.motion.returnSeconds+.4f);
            Assert.That(camera.WorldToViewportPoint(menu.motion.nozzle.position).x,Is.GreaterThan(.6f),"Back on the right side; the mouse still sways it");
            Assert.That(menu.motion.can.localScale.x,Is.EqualTo(scale.x).Within(.001f));
        }
        // The startup video holds the input disabled: nothing may play behind it, and then everything appears together.
        [UnityTest] public IEnumerator TheCanAndTheFirstWordAppearWithTheLogo()
        {
            void Cover(Scene scene,LoadSceneMode mode){Object.FindFirstObjectByType<MenuInput>().enabled=false;}
            SceneManager.sceneLoaded+=Cover;
            try{yield return SceneManager.LoadSceneAsync(Scene);}finally{SceneManager.sceneLoaded-=Cover;}
            menu=Object.FindFirstObjectByType<MainMenuController>();var logo=Object.FindFirstObjectByType<MenuLogoMotion>();
            Camera camera=menu.motion.cameraController.menuCamera;
            yield return new WaitForSecondsRealtime(.8f);
            Assert.That(logo.IsPlaying,Is.False);Assert.That(menu.motion.HasEntered,Is.False);Assert.That(menu.painter.IsPainting,Is.False);Assert.That(menu.painter.StrokeCount,Is.Zero);
            Assert.That(camera.WorldToViewportPoint(menu.motion.nozzle.position).y,Is.LessThan(0),"Hidden under the frame");
            menu.input.enabled=true;yield return Ready();
            Assert.That(menu.painter.StrokeCount,Is.EqualTo(1));
            Assert.That(logo.Clock,Is.InRange(1.5f,MenuLogoMotion.LockSeconds),"The word finishes while the logo is still painting itself");
            yield return new WaitForSecondsRealtime(menu.motion.returnSeconds+.4f);
            Assert.That(camera.WorldToViewportPoint(menu.motion.nozzle.position).y,Is.GreaterThan(.2f));
        }
        [UnityTearDown] public IEnumerator Teardown()
        {
            if(gamepad!=null)InputSystem.RemoveDevice(gamepad);
            if(keyboard!=null)InputSystem.RemoveDevice(keyboard);
            gamepad=null;keyboard=null;
            if(menu)menu.Back();
            yield return null;
        }
        [UnityTest] public IEnumerator KeyboardAndGamepadNavigateTheProjectActionMap()
        {
            keyboard=InputSystem.AddDevice<Keyboard>();
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.RightArrow));
            yield return null;yield return null;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            yield return new WaitForSecondsRealtime(1.8f);
            Assert.That(menu.SelectedIndex,Is.EqualTo(1));Assert.That(menu.IsReady,Is.True);
            gamepad=InputSystem.AddDevice<Gamepad>();
            InputSystem.QueueStateEvent(gamepad,new GamepadState().WithButton(GamepadButton.DpadLeft));
            yield return null;yield return null;
            InputSystem.QueueStateEvent(gamepad,new GamepadState());
            yield return new WaitForSecondsRealtime(1.8f);
            Assert.That(menu.SelectedIndex,Is.Zero);Assert.That(menu.painter.StrokeCount,Is.EqualTo(3));
        }
        [UnityTest] public IEnumerator SpamStaysBoundedAndFinishesCoherently()
        {
            for(int i=0;i<1000;i++)menu.Navigate(i%3==0?-1:1);
            Assert.That(menu.QueuedInputs,Is.LessThanOrEqualTo(4));
            yield return new WaitForSecondsRealtime(6.5f);
            Assert.That(menu.IsReady,Is.True);Assert.That(menu.QueuedInputs,Is.Zero);
            Assert.That(menu.painter.StrokeCount,Is.InRange(2,6));
            Assert.That(menu.motion.IsTurning,Is.False);
        }
        [UnityTest] public IEnumerator HundredsOfPaintingsKeepFixedTexturesAndObjects()
        {
            int objects=Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length;
            for(int i=0;i<300;i++)menu.painter.Begin(menu.options[i%4],i%4);
            yield return new WaitForSecondsRealtime(1.1f);
            Assert.That(menu.painter.StrokeCount,Is.EqualTo(301));
            Assert.That(menu.painter.TextureCount,Is.EqualTo(2));
            Assert.That(Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length,Is.EqualTo(objects));
            var rts=Resources.FindObjectsOfTypeAll<RenderTexture>().Where(t=>t.name.StartsWith("Menu wall ")).ToArray();
            Assert.That(rts.Length,Is.EqualTo(2));
            Assert.That(rts.All(t=>t.width==2048&&t.height==1024),Is.True);
        }
        [UnityTest] public IEnumerator CancelClosesSubmenuAndReloadResetsWall()
        {
            menu.Navigate(1);yield return Ready();menu.Confirm();
            Assert.That(menu.submenu.IsOpen,Is.True);menu.Back();Assert.That(menu.submenu.IsOpen,Is.False);
            yield return SceneManager.LoadSceneAsync(Scene);menu=Object.FindFirstObjectByType<MainMenuController>();yield return Ready();
            Assert.That(menu.SelectedIndex,Is.Zero);Assert.That(menu.painter.StrokeCount,Is.EqualTo(1));
        }
        [UnityTest] public IEnumerator TheGalleryHasACaptionedPhotoPerPageAndTheBookClosesItself()
        {
            var submenu=menu.submenu;
            Assert.That(submenu.gallery,Is.Not.Empty);Assert.That(submenu.gallery,Is.Unique);Assert.That(submenu.gallery,Has.None.Null);
            Assert.That(submenu.captions.Length,Is.EqualTo(submenu.gallery.Length));
            var book=submenu.GetComponentsInChildren<Canvas>(true).Single(c=>c.name=="Blackbook · submenus").gameObject;
            Assert.That(book.activeSelf,Is.False);
            menu.Navigate(1);yield return Ready();menu.Confirm();
            Assert.That(book.activeSelf,Is.True);
            for(int i=0;i<=submenu.gallery.Length;i++){menu.Navigate(i==0?-1:1);yield return new WaitForSecondsRealtime(.1f);}
            Assert.That(menu.SelectedIndex,Is.EqualTo(1),"The arrows turn photos, not the menu");
            menu.Back();yield return new WaitForSecondsRealtime(1);
            Assert.That(book.activeSelf,Is.False);
        }
        [UnityTest] public IEnumerator PlayUsesPaintTransitionAndLoadsGameplay()
        {
            menu.Confirm();string destination=menu.options[0].scenePath;
            float timeout=Time.realtimeSinceStartup+60f;
            while(!menu.transition.IsBusy&&Time.realtimeSinceStartup<timeout)yield return null;
            Assert.That(menu.transition.IsBusy,Is.True);
            Assert.That(menu.transition.photos,Is.Not.Empty.And.All.Not.Null);
            Assert.That(menu.transition.inkPlane.sharedMaterial.GetTexture("_PhotoB"),Is.SameAs(menu.transition.photos[0]),"The loading screen opens on a game capture, not on black");
            while(SceneManager.GetActiveScene().path!=destination&&Time.realtimeSinceStartup<timeout)yield return null;
            Assert.That(SceneManager.GetActiveScene().path,Is.EqualTo(destination));
            while(Object.FindFirstObjectByType<MenuTransition>()!=null&&Time.realtimeSinceStartup<timeout)yield return null;
            Assert.That(Object.FindFirstObjectByType<MenuTransition>(),Is.Null);
        }
    }
}
