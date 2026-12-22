using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

internal sealed partial class ObraSequence
{
    RectTransform edition;
    readonly ObraNewsprint[] leaves = new ObraNewsprint[3];
    RenderTexture negative, portrait, front;
    Material newsprint, portraitPrint, coverStock, insideStock;
    AudioClip rustle;
    bool flying;

    void BuildEdition()
    {
        rustle = Resources.Load<AudioClip>("CiudadNueva/CallePliego");
        var stock = Resources.Load<Shader>("UI/ObraNewsprint");
        coverStock = new Material(stock);
        insideStock = new Material(stock);
        insideStock.SetFloat("_Inside",1);
        edition = Panel("La Calle · Pliegos",screen,0,0,784,980);
        for (int i=leaves.Length-1;i>=0;i--)
        {
            var leaf = Panel("Pliego "+i,edition,0,0,784,980).gameObject.AddComponent<ObraNewsprint>();
            leaf.material = i==0 ? coverStock : insideStock;
            leaf.raycastTarget = false;
            leaves[i] = leaf;
        }
        edition.gameObject.SetActive(false);
    }

    TMP_FontAsset titles, bodyType;
    RenderTexture profile, order;

    // Una sola impresión por edición. El mismo papel se curva con sus fotos y tipos.
    RectTransform PressBed(Camera lens, float w, float h, Color stock)
    {
        var page = Panel("Mesa de impresión",null,0,0,w,h);
        page.gameObject.hideFlags = HideFlags.HideAndDontSave;
        page.position = new Vector3(0,-2500,0);
        var canvas = page.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = lens;
        lens.cullingMask=1<<31;
        lens.transform.SetPositionAndRotation(page.position-Vector3.forward*10,Quaternion.identity);
        lens.orthographic=true;
        lens.orthographicSize=h*.5f;
        lens.farClipPlane=20;
        lens.nearClipPlane=.3f;
        lens.clearFlags=CameraClearFlags.SolidColor;
        lens.backgroundColor=stock;
        return page;
    }

    static RenderTexture PrintSheet(Camera lens,RectTransform page,string name)
    {
        try
        {
            foreach (var child in page.GetComponentsInChildren<Transform>()) child.gameObject.layer=31;
            Canvas.ForceUpdateCanvases();
            return Expose(lens,(int)page.rect.width*2,(int)page.rect.height*2,name);
        }
        finally
        {
            page.gameObject.SetActive(false);
            Object.Destroy(page.gameObject);
        }
    }

    void PrintOrder(Camera lens)
    {
        titles=Resources.Load<TMP_FontAsset>("UI/PrensaTrailers");
        bodyType=Resources.Load<TMP_FontAsset>("UI/PrensaSpaceLight");
        var page=PressBed(lens,512,164,Color.black);
        var type=Label(page,0,0,360,210,titles,166,Color.white);
        type.text="BORRAR";
        type.characterSpacing=10;
        type.rectTransform.localScale=new Vector3(1.19f,1,1);
        type.alignment=TextAlignmentOptions.Midline;
        order=PrintSheet(lens,page,"Ocre · Orden de borrado");
        mural.SetTexture("_Order",order);
    }

    void PrintCover(Camera lens)
    {
        var black = new Color32(23,22,21,255);
        var red = new Color32(187,32,24,255);
        var paper = new Color32(245,239,219,255);
        var page = PressBed(lens,784,980,paper);
        void Rule(float y,float h) => Stripe(page,0,y,730,h,black);
        TMP_Text Type(string copy,float x,float y,float w,float size,TMP_FontAsset font,Color color,
            TextAlignmentOptions align=TextAlignmentOptions.Midline)
        {
            var line = Label(page,x,y,w,size*1.25f,font,size,color);
            line.fontSizeMin=12;
            line.alignment=align;
            line.text=copy;
            return line;
        }
        const TextAlignmentOptions left=TextAlignmentOptions.MidlineLeft;
        const TextAlignmentOptions right=TextAlignmentOptions.MidlineRight;
        Stripe(page,0,0,784,980,paper);
        Rule(465,3);
        Type("SANTIAGO DE CHILE",-267,445,196,18,bodyType,black,left);
        Type("MIÉRCOLES 6 DE ABRIL DE 1994",0,445,332,18,bodyType,black);
        Type(evening ? "AÑO VI   Nº 1.825" : "AÑO VI   Nº 1.824",267,445,196,18,bodyType,black,right);
        Stripe(page,-80,350,570,150,red);
        Type("LA CALLE",-80,350,525,174,titles,paper).characterSpacing=9;
        Stripe(page,218,350,2,150,black);
        Type("EDICIÓN",298,406,130,21,bodyType,black);
        Type(evening ? "TARDE" : "MAÑANA",298,367,130,52,titles,black);
        Stripe(page,298,338,130,2,black);
        Type("$ 100",298,305,130,59,titles,black);
        Rule(262,5);
        string headline=evening ? (detected ? "TRAS LA PISTA DEL AUTOR" : "SE LES ESCAPÓ") :
            exposed ? "LO VIERON DESDE LA MICRO" : large ? "RAYARON EL CIELO" : "GRAFFITI EN LAS ALTURAS";
        Type(headline,0,194,730,128,titles,black);
        string deck=evening ? "La brigada de Ciudad Clara tapó el graffiti. Del autor, ni rastro." :
            "Desde la primera micro se veía el graffiti en el cartel de la obra.";
        Type(deck,0,115,730,24,bodyType,black);

        if (!newsprint)
        {
            newsprint=new Material(Resources.Load<Shader>("UI/ObraPress"));
            portraitPrint=new Material(newsprint);
            portraitPrint.SetFloat("_Stock",1);
        }
        void Photo(string title,RenderTexture source,Material mat,float x,float w)
        {
            Stripe(page,x,-74,w+4,334,black);
            var pic=Panel(title,page,x,-74,w,330).gameObject.AddComponent<RawImage>();
            pic.texture = source;
            pic.material = mat;
            pic.raycastTarget=false;
        }
        Photo("Mural",negative,newsprint,123,480);
        Photo("Maikol",evening && profile ? profile : portrait,portraitPrint,-245,236);
        Type(evening ? "El mural de la obra antes de que lo cubriera la brigada." :
            "El joven enmascarado y la pieza que dejó en el cartel.",-52,-263,626,20,bodyType,black,left);
        Type("PÁG. 3",311,-263,108,19,bodyType,black,right);
        Rule(-283,2);
        void Column(float x,string a,string b,string c,string d)
        {
            string[] lines={a,b,c,d};
            for (int j=0;j<lines.Length;j++)
                Type(lines[j],x,-304-j*26,348,21,bodyType,black,left);
        }
        if (!evening)
        {
            Column(-191,"El nochero oyó caer una lata.","Cuando subió a mirar, ya no","quedaba nadie. La pintura","todavía estaba fresca.");
            Column(191,"El chofer bajó la velocidad.","En los asientos del fondo,","una pasajera se paró para","mirar por la ventana.");
        }
        else
        {
            Column(-191,"La brigada llegó con rodillos","y dos tarros de pintura blanca.","En la cancha, los cabros ya se","pasaban el diario de la mañana.");
            if (detected)
                Column(191,"Una cámara captó al joven","cuando cruzaba los techos.","Hasta el cierre de esta edición","no había detenidos.");
            else
                Column(191,"Los focos de la brigada sólo","alumbraron ropa tendida.","El joven se perdió de vista","entre los bloques.");
        }
        Stripe(page,0,-343,2,106,black);
        Rule(-404,3);
        Stripe(page,-272,-435,186,44,red);
        Type("CIUDAD CLARA",-272,-435,172,37,titles,paper);
        Type(evening ? "La brigada seguirá de ronda por el barrio" :
            "Ordenan borrar el mural antes del mediodía",99,-435,530,24,bodyType,black,left);
        Rule(-467,3);
        front=PrintSheet(lens,page,"La Calle · Portada");
        foreach (var leaf in leaves) leaf.texture=front;
    }

    // Guardar la pieza antes de que la brigada cubra el cartel.
    void Shoot(Bounds art)
    {
        if (negative && (official || front)) return;
        var go = new GameObject("La Calle · Cámara de prensa", typeof(Camera));
        go.hideFlags = HideFlags.HideAndDontSave;
        var lens = go.GetComponent<Camera>();
        lens.enabled = false;
        lens.orthographic = true;
        lens.useOcclusionCulling = false;
        lens.clearFlags = CameraClearFlags.SolidColor;
        lens.allowHDR = false;
        lens.allowMSAA = false;
        try
        {
            if (!negative)
            {
                // Exclude the writer standing between the lens and the painted plane.
                lens.cullingMask = camera.cullingMask & ~(1 << LayerMask.NameToLayer("UI"));
                lens.backgroundColor = Color.gray;
                lens.nearClipPlane = 5.65f;
                lens.farClipPlane = 120;
                lens.transform.SetPositionAndRotation(focus+normal*6,Quaternion.LookRotation(-normal));
                float width = new Vector2(art.size.x,art.size.z).magnitude;
                const int pixelsWide = 2048, pixelsHigh = 1408;
                const float aspect = (float)pixelsWide/pixelsHigh;
                lens.orthographicSize = Mathf.Max(.48f, .56f*Mathf.Max(art.size.y+.22f,(width+.22f)/aspect));
                negative = Expose(lens,pixelsWide,pixelsHigh,"La Calle · Mural");
                // La portada conserva su encuadre. Para el Ocre ajustar ambos ejes
                // con una sola escala, dejando margen para el ancho de la boquilla.
                float bannerAspect = poster.rect.width * poster.lossyScale.x /
                    Mathf.Max(.01f,poster.rect.height * poster.lossyScale.y);
                float visibleHeight = Mathf.Max((art.size.y+.22f)/.86f,(width+.22f)/(.91f*bannerAspect));
                float scale = Mathf.Max(.48f,visibleHeight/(2*lens.orthographicSize));
                mural.SetVector("_PrintScale",new Vector4(scale*bannerAspect/aspect,scale,0,0));
            }
            if (!official && !portrait) PhotographWriter(lens);
            if (!order) PrintOrder(lens);
            if (!official && !front) PrintCover(lens);
        }
        finally { Object.Destroy(go); }
    }

    void PhotographWriter(Camera lens)
    {
        // Freeze just the dressed mesh, not the gameplay rig or its comic outline passes.
        SkinnedMeshRenderer skin = null;
        var modelRoot = player.visualRoot ? player.visualRoot : player.transform;
        foreach (var candidate in modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (!candidate.sharedMesh || candidate.name.Contains("Plate - ")) continue;
            if (!skin || candidate.sharedMesh.vertexCount > skin.sharedMesh.vertexCount) skin = candidate;
        }
        if (!skin) return;
        Transform head = null;
        foreach (Transform bone in skin.bones)
            if (bone && bone.name.EndsWith(":Head")) { head = bone; break; }

        var pose = new Mesh { name = "Maikol · Posado de prensa" };
        var standIn = new GameObject("Negativo · Maikol",typeof(MeshFilter),typeof(MeshRenderer));
        standIn.hideFlags = HideFlags.HideAndDontSave;
        standIn.layer = 31;
        try
        {
            skin.BakeMesh(pose);
            standIn.GetComponent<MeshFilter>().sharedMesh = pose;
            var model = standIn.GetComponent<MeshRenderer>();
            model.sharedMaterials = skin.sharedMaterials;
            model.shadowCastingMode = ShadowCastingMode.Off;
            model.receiveShadows = false;
            // Dos encuadres con la grúa y el barrio reales. Girar la copia, nunca el jugador.
            var center = head ? head.position : skin.bounds.center+Vector3.up*skin.bounds.extents.y*.68f;
            var facing = head ? head.forward : player.transform.forward;
            lens.cullingMask = (camera.cullingMask & ~(1<<LayerMask.NameToLayer("UI"))) | (1<<standIn.layer);
            lens.orthographic=false;
            lens.nearClipPlane=.1f;
            lens.farClipPlane=camera.farClipPlane;
            lens.clearFlags=CameraClearFlags.Skybox;
            var mid=wall+normal*4;
            RenderTexture Portrait(Vector3 view,float yaw,float halfHeight)
            {
                var turn=Quaternion.LookRotation(Quaternion.AngleAxis(yaw,Vector3.up)*view) *
                    Quaternion.Inverse(Quaternion.LookRotation(facing));
                standIn.transform.SetPositionAndRotation(mid+turn*(skin.transform.position-center),turn*skin.transform.rotation);
                var at=mid-Vector3.up*.025f+Vector3.Cross(Vector3.up,-view)*.025f;
                var offset=view*2.6f+Vector3.up*.15f;
                lens.transform.SetPositionAndRotation(at+offset,Quaternion.LookRotation(-offset));
                lens.fieldOfView=2*Mathf.Atan(halfHeight/2.6f)*Mathf.Rad2Deg;
                return Expose(lens,708,990,"La Calle · Maikol");
            }
            portrait=Portrait(Vector3.forward,-29,.55f);
            profile=Portrait(-normal,-43,.51f);
        }
        finally
        {
            standIn.SetActive(false);
            Object.Destroy(standIn);
            Object.Destroy(pose);
        }
    }

    static RenderTexture Expose(Camera lens,int w,int h,string name)
    {
        var film = new RenderTexture(w,h,24,RenderTextureFormat.ARGB32)
        {
            name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
        };
        lens.aspect = (float)w/h;
        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = film };
        if (RenderPipeline.SupportsRenderRequest(lens,request))
            RenderPipeline.SubmitRenderRequest(lens,request);
        else
        {
            lens.targetTexture = film;
            lens.Render();
            lens.targetTexture = null;
        }
        return film;
    }

    const float PaperIn = 3.35f, PaperCut = PaperIn+5.48f;
    void FrontPage(float t)
    {
        if (t < 0 || t > 6.5f)
        {
            if (flying) CloseEdition();
            return;
        }
        if (!flying)
        {
            flying=true;
            edition.gameObject.SetActive(true);
            if (rustle) sound.PlayOneShot(rustle,.53f);
        }
        float lift=1-Ease(t/1.29f);
        float settle= Mathf.Max(t-1.03f,0);
        float bounce= Mathf.Sin(10*settle)*Mathf.Exp(-4*settle);
        float gust=Ease((t-4.58f)/.92f);
        float away=Ease((t-5.49f)/.93f);
        float width=screen.rect.width;
        float fit=Mathf.Min(1,width/925);
        float distance=width*.5f+530;
        float passScale=Mathf.Max(width/636,2.85f);
        // First the folded spine catches the air, then the lower half snaps open.
        // On the next gust the paper fills the lens and masks the cut to the other block.
        float size=Mathf.Lerp(fit*(.945f-.57f*lift+.042f*bounce*motion),passScale,gust);
        float x=-distance*lift + away*(width*.5f+700*passScale);
        float y=-469*lift+motion*(176*Mathf.Sin(Mathf.PI*lift)+31*bounce-46*gust)+280*away;
        edition.anchoredPosition=new Vector2(x,y);
        edition.localScale=Vector3.one*size;
        float roll=motion*(-2.1f-24*lift+7*bounce+4*gust-19*away+.53f*Mathf.Sin(1.63f*t));
        edition.localRotation=Quaternion.Euler(0,0,roll);
        for (int i=0;i<leaves.Length;i++)
        {
            var leaf=leaves[i];
            float lag=i*motion*(1+lift*6+gust*2);
            leaf.rectTransform.anchoredPosition=new Vector2(-lag*6,-lag*5);
            leaf.rectTransform.localRotation=Quaternion.Euler(0,0,lag*(i==1 ? 1.4f : -.85f));
            leaf.Pose(t,motion,i);
        }
    }

    void CloseEdition()
    {
        flying=false;
        if (edition) edition.gameObject.SetActive(false);
    }

    void SecondEdition()
    {
        evening=true;
        var go=new GameObject("La Calle · Cierre",typeof(Camera));
        var lens=go.GetComponent<Camera>();
        lens.enabled=false;
        lens.orthographic=true;
        lens.clearFlags=CameraClearFlags.SolidColor;
        lens.allowHDR=lens.allowMSAA=lens.useOcclusionCulling=false;
        var previous=front;
        try { PrintCover(lens); }
        finally { Object.Destroy(go); Object.Destroy(previous); }
    }

    void ReleasePrint()
    {
        if (front) Object.Destroy(front);
        if (insideStock) Object.Destroy(insideStock);
        if (coverStock) Object.Destroy(coverStock);
        if (newsprint) Object.Destroy(newsprint);
        if (portraitPrint) Object.Destroy(portraitPrint);
        if (negative) Object.Destroy(negative);
        if (profile) Object.Destroy(profile);
        if (order) Object.Destroy(order);
    }
}
