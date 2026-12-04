using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object=UnityEngine.Object;

public static partial class CiudadNuevaLayout
{
    static T Ensure<T>(GameObject obj) where T:Component => obj.TryGetComponent<T>(out var c)?c:obj.AddComponent<T>();

    [MenuItem("FLOWSTATE/Ciudad Nueva/2 · Conectar capítulo")]
    public static void Connect()
    {
        var scene=SceneManager.GetActiveScene();
        if(scene.path!=ScenePath)throw new InvalidOperationException("Se requiere la escena CiudadNueva_L01.");
        root=GameObject.Find(RootName).transform;
        var nodes=root.GetComponentsInChildren<Transform>(true);
        Transform Get(string name)=>nodes.First(t=>t.name==name);
        GameObject Obj(string name)=>Get(name).gameObject;
        var systems=Obj("00_LevelSystems");
        var mission=Ensure<CiudadNuevaMission>(systems);
        var bridge=Ensure<CiudadNuevaPaintBridge>(root.gameObject);bridge.mission=mission;
        var e=Ensure<CiudadNuevaRielEncounter>(Obj("07_Riel"));
        var world=Ensure<CiudadNuevaWorld>(systems);
        world.mission=mission;world.paint=bridge;world.encounter=e;
        world.player=e.player=Object.FindFirstObjectByType<FPSController>();
        world.body=e.player.GetComponent<CharacterController>();
        world.view=e.player.GetComponentInChildren<Camera>(true);
        if(!world.view)world.view=Camera.main;
        world.ending=Ensure<Camera>(Obj("CN_A06_FinalShot"));world.ending.CopyFrom(world.view);
        world.ending.transform.position=P(-132,158,-980);world.ending.transform.LookAt(P(-185,130,-1180));
        world.ending.ResetWorldToCameraMatrix();world.ending.ResetProjectionMatrix();
        world.ending.enabled=false;world.ending.fieldOfView=56;world.ending.farClipPlane=1800;
        world.operation=Obj("CN_A06_CleanupOperation");world.gate=Obj("CN_A03_ServiceGate");world.latch=Obj("CN_A03_ServiceLatch");world.crate=Obj("CN_A02_MaterialBoxPickup");
        world.whitewash=Get("CN_A06_MuralErasure");world.rollers=nodes.Where(t=>t.name.StartsWith("Rodillo ")).Where(t=>t.name!="Rodillo de cal").ToArray();
        world.checkpoints=nodes.Where(t=>t.parent && t.parent.name=="10_Checkpoints").ToArray();
        e.lockOn=e.player.GetComponent<CombatLockOnController>();e.navigationPoints=nodes.Where(t=>t.name.StartsWith("Camino_RIEL_")).OrderBy(t=>t.name).ToArray();e.billboardMeetingPoint=e.navigationPoints[3];
        e.witnesses=new[]{Get("CN_A02_RielTerritory"),Get("CN_A02_KioskInteraction"),Get("CN_A02_NeighborDialogue")};
        e.rivals=nodes.Where(t=>t.name.StartsWith("CN_A05_RielEntry_")).Select(t=>{
            var old=t.GetComponent<CapsuleCollider>();if(old)Object.DestroyImmediate(old);
            var r=Ensure<CiudadNuevaRielRival>(t.gameObject);
            var c=t.GetComponent<CharacterController>();c.height=1.85f;c.radius=.34f;c.center=P(0,.925f,0);c.stepOffset=.34f;
            r.visual=t.GetChild(0);r.animator=r.visual.GetComponentInChildren<Animator>();return r;
        }).ToArray();
        mission.definition=Resources.Load<CnMissionDefinition>("CiudadNueva/PisarElCielo");mission.book=Object.FindFirstObjectByType<QuickGraffitiBook>(FindObjectsInactive.Include);
        void Pin(CnEvent action,string id)=>mission.RegisterMapPoint(action,Get(id));
        Pin(CnEvent.Accept,"CN_A01_LataInteraction");Pin(CnEvent.Plaza,"CN_A02_PlazaEntered");Pin(CnEvent.Rooftops,"CN_A02_RooftopAccess");Pin(CnEvent.ServiceRoad,"CN_A02_ServiceRoadAccess");Pin(CnEvent.TowerPerimeter,"CN_A03_TowerPerimeter");Pin(CnEvent.UpperPlatform,"CN_A03_UpperPlatform");
        void Point(string id,CnEvent action,string hint="",string line=""){
            var t=nodes.First(a=>a.name==id && a.GetComponent<Collider>());
            var p=Ensure<CiudadNuevaPoint>(t.gameObject);p.world=world;p.action=action;p.volume=t.GetComponent<Collider>().isTrigger;p.prompt=hint.Length==0?"":"[E] "+hint;p.line=line;
        }
        Point("CN_A01_IntroTrigger",CnEvent.Intro);
        Point("CN_A01_LataInteraction",CnEvent.Accept,"Hablar con Lata","Lata: «Nos pisaron la firma y todos la vieron. Mira el cartel de la torre, el que da a la plaza. Quiero que pongái nuestro nombre arriba».");
        Point("CN_A01_NinaInteraction",CnEvent.Nina,"Hablar con Nina","Nina: «Por la fuente se llega a la escala. Por los techos nadie te sigue. Fíjate bien en esa firma antes de taparla».");
        Point("CN_A01_PaintSupplies",CnEvent.Supplies,"Preparar aerosoles","Latas listas. Frente a un muro, Q abre el modo graffiti. R agita la lata y Tab cambia la boquilla.");
        Point("CN_A01_NotebookMap",CnEvent.Map,"Abrir plano y libreta");
        Point("CN_A01_BaseExit",CnEvent.LeaveBase,"","Pisar el cielo · Busca el cartel ocre bajo el panel magenta.");
        Point("CN_A02_PlazaEntered",CnEvent.Plaza);
        Point("CN_A02_RooftopAccess",CnEvent.Rooftops);
        Point("CN_A02_ServiceRoadAccess",CnEvent.ServiceRoad);
        Point("CN_A02_FirstTagStart",CnEvent.FirstTagStart,"Hablar con Tilo","Tilo: «Ahí junto al aljibe te guardé un panel. Déjate una firma tuya, como te salga».");
        Point("CN_A02_KioskInteraction",CnEvent.Kiosk,"Hablar con el quiosquero","Quiosquero: «Se me quedó la caja bajo el puente norte, junto a la bajada al canal. ¿La traís a la vuelta?»");
        Point("CN_A02_MaterialBoxPickup",CnEvent.BoxPickup,"Recoger la caja","La etiqueta dice Quiosco de la Fuente. Lleva la caja de vuelta.");
        Point("CN_A02_MuralInspection",CnEvent.Mural,"Inspeccionar la cal","La pintura está fresca. Asoman las hojas de un jardín y el sello de Ciudad Clara.");
        Point("CN_A02_NeighborDialogue",CnEvent.Neighbor,"Conversar con Eliana","Eliana: «Esas hojas las hizo mi hijo. Vienen de noche y a la mañana dicen que aquí nunca hubo nada».");
        Point("CN_A02_SecretRouteDiscovery",CnEvent.SecretRoute);
        Point("CN_A02_RoofClue",CnEvent.Evidence,"Leer el parte","Orden 43. Cubrir las firmas antes del amanecer. Las latas llevan el mismo sello que la plaza.");
        Point("CN_A02_RielTerritory",CnEvent.ServiceRoad,"Hablar con el escritor","RIEL: «Esa firma de ustedes apareció después de la cal. Pregunta quién pasó con brochas anoche».");
        Point("CN_A03_ServiceLatch",CnEvent.Latch,"Soltar el pestillo","Cede el pestillo. La vía auxiliar queda abierta.");
        Point("CN_A03_TowerPerimeter",CnEvent.TowerPerimeter,"","Sube por las escaleras de mantenimiento. La plaza queda detrás.");
        Point("CN_A03_LandingCheckpoint",CnEvent.Landing,"","Descanso de inspección · progreso guardado.");
        Point("CN_A03_WhitewashedTags",CnEvent.WhiteTags,"Inspeccionar las capas","Bajo la segunda mano de cal se distinguen letras de las dos crews.");
        Point("CN_A03_CiudadClaraEvidence",CnEvent.Evidence,"Examinar los tarros","Parte de trabajo: «Recuperación de fachada». Firma Ciudad Clara.");
        Point("CN_A03_UpperPlatform",CnEvent.UpperPlatform,"","Pinta libremente. Para terminar, sal del modo graffiti y mira el puesto de firma.");
        Point("CN_A04_FalseSignatureInspection",CnEvent.FalseSignature,"Comparar la firma","La marca imita a la crew. Hasta la pintura coincide con la del operativo.");
        Point("CN_A04_ArtworkConfirmation",CnEvent.FalseSignature,"Dar la obra por terminada");
        Point("CN_A06_PlazaReturn",CnEvent.PlazaReturn);
        void Paint(string id,CiudadNuevaPaintRole role){
            var p=Ensure<CiudadNuevaPaintSurface>(Obj(id));p.surfaceId=id;p.role=role;
        }
        Paint("CN_A01_PracticeWall",CiudadNuevaPaintRole.Practice);Paint("CN_A02_FirstTagSurface",CiudadNuevaPaintRole.Rooftop);
        Paint("CN_A02_ServiceTag",CiudadNuevaPaintRole.Free);Paint("CN_A02_PlazaLibre",CiudadNuevaPaintRole.Free);
        Paint("CN_A04_RielMainSurface",CiudadNuevaPaintRole.RielMain);Paint("CN_A04_RespectSideSurface",CiudadNuevaPaintRole.SidePanel);Paint("CN_A04_ExposeWhiteStrip",CiudadNuevaPaintRole.WhiteStrip);
        var hud=systems.transform.Find("Diálogo y contexto");
        if(!hud){
            hud=new GameObject("Diálogo y contexto",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler)).transform;hud.SetParent(systems.transform,false);
            var canvas=hud.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=45;
            var scaler=hud.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1600,900);
        }
        TMP_Text TextLine(string name,float y,float height,int size){
            var child=hud.Find(name);
            if(!child){child=new GameObject(name,typeof(RectTransform)).transform;child.SetParent(hud,false);}
            var txt=Ensure<TextMeshProUGUI>(child.gameObject);var rect=txt.rectTransform;
            rect.anchorMin=new Vector2(.12f,y);rect.anchorMax=new Vector2(.88f,y);rect.sizeDelta=new Vector2(0,height);
            txt.font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/05_Tipografias/SpaceGrotesk-Bold SDF.asset");txt.fontSize=size;txt.color=new Color(1,.97f,.86f);txt.alignment=TextAlignmentOptions.Center;txt.raycastTarget=false;txt.text="";
            var shadow=Ensure<Shadow>(child.gameObject);shadow.effectColor=Color.black;shadow.effectDistance=new Vector2(2,-2);return txt;
        }
        world.prompt=TextLine("Interacción",.30f,75,24);world.subtitle=TextLine("Voces",.145f,110,30);
        DressResidents(world);
        Transform Eye(string id){
            var actor=Get(id);
            var eye=actor.Find("Mirada");
            if(!eye)eye=Node("Mirada",actor,actor.position+Vector3.up*1.85f);
            eye.rotation=actor.Find("Modelo provisional").rotation;
            return eye;
        }
        e.witnesses=new[]{Eye("CN_A02_RielTerritory"),Eye("CN_A02_KioskInteraction"),Eye("CN_A02_NeighborDialogue")};
        var workshop=Get("01_CrewBase");
        if(!workshop.Find("SALIDA A LA CALLE")){
            Label("SALIDA A LA CALLE",P(-246.55f,39.36f,-1093.5f),.45f,6,-90,false,null,workshop);
        }
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
    }
}

