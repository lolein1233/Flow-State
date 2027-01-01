using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;
namespace FlowState.Menu
{
    public sealed class MenuTransition : MonoBehaviour
    {
        public Renderer inkPlane;
        [Header("Loading presentation")]
        [Min(.25f)] public float minimumLoadingSeconds=12f;
        [Min(0f)] public float completedHoldSeconds=.5f;
        [Tooltip("Where the logo sits and how large it is, seen from the loading camera.")]
        public Vector3 logoOffset=new Vector3(-2.98f,-2.79f,0);
        [Range(.2f,1.2f)] public float logoScale=.44f;
        public TMP_FontAsset loadingFont;
        [Tooltip("Game captures shown behind the logo while the scene loads, in order. Each load starts on a different one.")]
        public Texture2D[] photos;
        [Min(1f)] public float photoSeconds=2.5f;
        int firstPhoto;
        Material ink;
        MenuLogoMotion logo;
        TextMeshPro word;
        float shownFor,photosUntil=float.PositiveInfinity;
        Vector3 logoHome;
        Camera overlay;
        public bool IsBusy {get;private set;}
        void Awake()
        {
            ink=new Material(inkPlane.sharedMaterial);inkPlane.sharedMaterial=ink;ink.SetFloat("_Progress",0);
            overlay=GetComponent<Camera>();
            overlay.GetUniversalAdditionalCameraData().renderType=CameraRenderType.Overlay;
            overlay.enabled=false;
        }
        public void Play(MenuOptionData option,GraffitiMenuPainter painter)
        {
            if(IsBusy)return;
            if(!Application.CanStreamedLevelBeLoaded(option.scenePath)) {Debug.LogError("Menu scene is not enabled in Build Settings: "+option.scenePath,this);return;}
            BuildLoadingScreen();
            IsBusy=true;painter.Save();DontDestroyOnLoad(gameObject);
            Attach(SceneManager.GetActiveScene(),LoadSceneMode.Single);
            SceneManager.sceneLoaded+=Attach;
            StartCoroutine(Load(option));
        }
        void Attach(Scene scene,LoadSceneMode mode)
        {
            var camera=Camera.main;
            if(!camera||camera==overlay)return;
            var stack=camera.GetUniversalAdditionalCameraData().cameraStack;
            if(stack!=null&&!stack.Contains(overlay))stack.Add(overlay);
            overlay.enabled=true;
        }
        IEnumerator Load(MenuOptionData option)
        {
            yield return Wipe(0,1,option.transitionDuration);
            if(logo)logo.gameObject.SetActive(true);
            word.gameObject.SetActive(true);
            var load=SceneManager.LoadSceneAsync(option.scenePath);
            if(load!=null)
            {
                load.allowSceneActivation=false;
                float elapsed=0;
                while(elapsed<minimumLoadingSeconds||load.progress<.9f)
                {
                    elapsed+=Time.unscaledDeltaTime;
                    AnimateLoading();
                    yield return null;
                }
                // Finish on the current capture: the scene activation freezes the frame and must not catch a crossfade.
                photosUntil=(Mathf.Floor(shownFor/photoSeconds)+1)*photoSeconds;
                for(float held=0;held<completedHoldSeconds;held+=Time.unscaledDeltaTime){AnimateLoading();yield return null;}
                load.allowSceneActivation=true;
                while(!load.isDone){AnimateLoading();yield return null;}
            }
            // Keep one rendered gameplay frame safely behind the opaque pigment.
            yield return null;yield return null;
            yield return ClearLoading();
            yield return Wipe(1,0,option.transitionDuration*.9f);
            Destroy(gameObject);
        }
        // The menu's own living logo, repainted over the game captures at the lower left, with the word at the lower right.
        void BuildLoadingScreen()
        {
            var source=FindFirstObjectByType<MenuLogoMotion>();
            // Its own lens: the menu's changes with the shape of the window and made the logo outgrow its corner.
            overlay.orthographic=false;overlay.farClipPlane=40f;overlay.fieldOfView=38f;
            // A usual load only has time for five.
            if(photos!=null)firstPhoto=Random.Range(0,photos.Length);
            ShowPhotos(0);
            if(source&&source.layers.Length>0)
            {
                // The layers are built around the menu camera's resting place; here that place is this camera.
                Vector3 hero=source.layers[0].sharedMaterial.GetVector("_HeroPosition");
                Transform original=source.layers[0].transform.parent;
                var copy=Instantiate(original.gameObject,transform);
                copy.SetActive(false);
                logoHome=(original.position-hero)+logoOffset;
                copy.transform.localScale=Vector3.one*logoScale;
                logo=copy.AddComponent<MenuLogoMotion>();
                logo.layers=copy.GetComponentsInChildren<Renderer>(true);
                logo.enabled=false;
                foreach(var layer in logo.layers)
                {
                    layer.gameObject.layer=inkPlane.gameObject.layer;
                    var paint=layer.material;
                    // Above the captures, which are themselves drawn after everything else.
                    paint.renderQueue+=1400;
                    paint.SetVector("_HeroPosition",transform.position);
                    // The loading camera has no tonemapping to compensate.
                    paint.SetFloat("_PrintTone",0);
                }
            }
            var label=new GameObject("Loading word",typeof(TextMeshPro));
            label.layer=inkPlane.gameObject.layer;label.transform.SetParent(transform,false);
            word=label.GetComponent<TextMeshPro>();
            if(loadingFont)word.font=loadingFont;
            word.text="CARGANDO...";word.color=Color.white;word.fontSize=WordSize;
            word.alignment=TextAlignmentOptions.BottomRight;word.textWrappingMode=TextWrappingModes.NoWrap;
            word.fontMaterial.renderQueue=4300;
            label.SetActive(false);
        }
        const float PhotoFade=.45f,PhotoZoomPerSecond=.012f;
        // Each capture drifts closer and dissolves into the next one; the list repeats if the load takes longer.
        void ShowPhotos(float seconds)
        {
            if(photos==null||photos.Length==0)return;
            int index=Mathf.FloorToInt(seconds/photoSeconds);float age=seconds-index*photoSeconds;
            ink.SetTexture("_PhotoA",photos[(firstPhoto+Mathf.Max(0,index-1))%photos.Length]);
            ink.SetTexture("_PhotoB",photos[(firstPhoto+index)%photos.Length]);
            ink.SetFloat("_ZoomA",1+PhotoZoomPerSecond*(age+photoSeconds));
            ink.SetFloat("_ZoomB",1+PhotoZoomPerSecond*age);
            ink.SetFloat("_Blend",index==0?1:Mathf.SmoothStep(0,1,age/PhotoFade));
        }
        const float WordSize=4.1f,WordDistance=10f,WordCycle=2.4f;
        void AnimateLoading()
        {
            shownFor+=Mathf.Min(Time.unscaledDeltaTime,.1f);
            Evaluate(shownFor);
        }
        // Deterministic: any frame of the loading screen can be inspected directly.
        public void Evaluate(float seconds)
        {
            ShowPhotos(Mathf.Min(seconds,photosUntil));
            // Both stay pinned to their corner at any aspect ratio.
            float slope=Mathf.Tan(overlay.fieldOfView*.5f*Mathf.Deg2Rad),half=WordDistance*slope;
            if(logo)
            {
                logo.transform.localPosition=logoHome+Vector3.right*((16f/9f-overlay.aspect)*logoHome.z*slope);
                logo.Evaluate(seconds%logo.repeatSeconds);
            }
            var box=word.rectTransform;box.pivot=new Vector2(1,0);box.sizeDelta=new Vector2(half,1);
            box.localPosition=new Vector3(half*(overlay.aspect-.07f),-half*.93f,WordDistance);box.localScale=new Vector3(.78f,1,1);
            // The word comes in, its three dots land one by one and it all fades to start again.
            float beat=seconds%WordCycle;
            word.maxVisibleCharacters=8+Mathf.Clamp(Mathf.FloorToInt((beat-.1f)/.4f),0,3);
            word.alpha=Mathf.SmoothStep(0,1,beat/.25f)*(1-Mathf.SmoothStep(0,1,(beat-WordCycle+.45f)/.3f));
        }
        // The logo tears off, like in the menu, before the game is revealed.
        IEnumerator ClearLoading()
        {
            float from=word.alpha;
            for(float t=0;t<.45f;t+=Mathf.Min(Time.unscaledDeltaTime,.05f))
            {
                if(logo)logo.Evaluate(logo.repeatSeconds-MenuLogoMotion.ExitSeconds*(1-t/.45f));
                word.alpha=from*(1-t/.45f);
                yield return null;
            }
            if(logo)logo.gameObject.SetActive(false);
            word.gameObject.SetActive(false);
        }
        IEnumerator Wipe(float from,float to,float duration)
        {
            float t=0;
            while(t<1)
            {
                t+=Time.unscaledDeltaTime/Mathf.Max(.1f,duration);
                float normalized=Mathf.Clamp01(t);
                float eased=to>from?1-Mathf.Pow(1-normalized,3):Mathf.SmoothStep(0,1,normalized);
                ink.SetFloat("_Progress",Mathf.Lerp(from,to,eased));
                yield return null;
            }
            ink.SetFloat("_Progress",to);
        }
        void OnDestroy()
        {
            SceneManager.sceneLoaded-=Attach;
            if(overlay)
            {
                foreach(var camera in Camera.allCameras)
                {
                    if(!camera||camera==overlay)continue;
                    var stack=camera.GetUniversalAdditionalCameraData().cameraStack;
                    if(stack!=null)stack.Remove(overlay);
                }
            }
            if(ink)Destroy(ink);
            if(logo)foreach(var layer in logo.layers)if(layer)Destroy(layer.sharedMaterial);
        }
    }
}
