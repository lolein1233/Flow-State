using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The editable scene is the source of the artwork, buttons and selection state.
// Only the binding and paper ephemera are built at runtime.
internal sealed class BlackbookBinder
{
    static readonly Color32 Ink = new(25, 24, 29, 255);
    static readonly Color32 Cream = new(252, 248, 233, 255);
    static readonly Color32[] Inks = {
        new(167, 249, 53, 255), new(247, 161, 202, 255), new(115, 197, 255, 255),
        new(255, 81, 59, 255), new(190, 152, 243, 255)
    };
    static readonly Color32[] Papers = {
        new(250, 249, 246, 255), new(246, 244, 238, 255), new(249, 247, 241, 255), new(244, 243, 240, 255)
    };
    readonly RectTransform paper, cover, tools, raised, leftPile, rightPile;
    readonly QuickGraffitiBook book;
    readonly Canvas canvas;
    readonly Material stock;
    // read: la de leer, para teclas, créditos y números. La manuscrita queda para lo que Maikol anota.
    readonly TMP_FontAsset body, hand, read;
    readonly List<Spread> spreads = new();
    readonly Dictionary<RectTransform, BlackbookCurl[]> curls = new();
    RectTransform moving;
    Transform home;
    int slot;
    RawImage cast;
    readonly float motion;
    readonly CanvasGroup toolGroup;
    int current, previous = -1, direction;
    float turn, age, closed;
    bool folding, dragging, rewinding;
    const float Half = 709;
    const float Height = 918;
    const float Block = 70;
    public const float CloseSeconds = .32f;

    sealed class Spread
    {
        public RectTransform root, left, right;
        public RectTransform leftRim, rightRim;
        public RawImage leftShade, rightShade;
    }

    public BlackbookBinder(RectTransform paper, QuickGraffitiBook book, Material stock)
    {
        this.paper = paper;
        canvas = paper.GetComponentInParent<Canvas>();
        this.book = book;
        this.stock = stock;
        motion = Mathf.Clamp01(PlayerPrefs.GetFloat("FS.Menu.Motion", 1f));
        hand = paper.Find(book ? "Título" : "Title").GetComponent<TMP_Text>().font;
        body = paper.Find(book ? "Edición" : "BlackbookEdition").GetComponent<TMP_Text>().font;
        if (book && book.titles) hand = book.titles;
        if (book && book.letters) body = book.letters;
        var lettering = book ? GraffitiBackpack.Lettering : null;
        read = lettering && lettering.ReadFont ? lettering.ReadFont : body;
        var night = Rect("Fondo de mesa", paper.parent, 0,0,0,0);
        night.anchorMin = Vector2.zero;
        night.anchorMax = Vector2.one;
        night.gameObject.AddComponent<Image>().color = book ? new Color32(126,127,130,255) : new Color32(10,10,12,255);
        night.SetSiblingIndex(paper.GetSiblingIndex());
        if (paper.TryGetComponent<Graphic>(out var surface)) surface.enabled = false;
        var baseLayer = Rect("Contratapa", paper);
        baseLayer.SetAsFirstSibling();
        Leather(baseLayer, 1);
        leftPile = Rect("Páginas anteriores",baseLayer);
        Leather(leftPile,-1);
        // The rest of the block: a blank leaf and the edges of a hundred more.
        foreach(int side in new[]{-1,1})
        {
            var pile = side<0 ? leftPile : baseLayer;
            Stock(pile,3,side*(Half+Block/2),0,Block,Height,Papers[1],pattern:side<0?101:2);
            Stock(pile,side<0?0:1,side*Half/2,-3,Half,Height,Papers[1],pattern:100);
        }
        rightPile = Rect("Páginas siguientes",baseLayer);
        raised = Rect("Hoja en el aire",paper);
        cast = Stock(raised,8,0,0,Half,Height,Color.clear);
        tools = Rect("Navegación", paper);
        toolGroup = tools.gameObject.AddComponent<CanvasGroup>();
        if (book) BuildCollection();
        else BuildPause();
        cover = Rect("Tapa negra", paper);
        if(book && spreads.Count>0) ReverseRim(spreads[0].leftRim,cover);
        Leather(cover,1);
        var mark = Rect("Marquilla",cover,355,270,482,128,-2);
        Stock(mark,9,0,0,482,128,new Color32(59,59,64,255));
        Text(mark,"FLOW STATE",hand,book && book.titles ? 42 : 94,0,0,445,118,Cream);
        if (book) Text(cover,"Blackbook de Maikol",body,42,348,161,560,56,Cream);
        else Text(cover,"BLACKBOOK     /     MAIKOL",body,26,348,161,560,56,Cream);
        Stock(cover,9,371,-95,688,8,new Color32(10,11,14,180),-19);
        Stock(cover,9,370,-90,688,4,new Color32(185,185,178,255),-19);
        Stock(cover,9,377,-91,19,14,new Color32(200,199,183,255),-19);
        Stock(cover,9,550,-316,204,86,Cream,6);
        Stock(cover,6,550,-316,185,54,Ink,6);
        RaiseTools();
    }

    void RaiseTools()
    {
        cover.SetAsLastSibling();
        raised.SetAsLastSibling();
        tools.SetAsLastSibling();
    }

    void Leather(Transform parent,int side)
    {
        const float width=Half+Block+22;
        float x=side*(width/2-9);
        if(parent!=cover) Stock(parent,8,x+14,-29,width*1.16f,1100,new Color(0,0,0,book?.6f:.86f));
        Stock(parent,2,x,0,width,950,new Color32(42,43,48,255));
    }

    RawImage Sheet(Transform parent, int index, int side)
    {
        int face=2*index+(side>0?1:0);
        // Keep the same stains on the exposed edge when the page is buried.
        // From 100 on the stock is clean: photographs carry their own dirt.
        int wear=!book ? 17 : book.Content(index)<0 ? 101 : 1;
        return Stock(parent,side<0?0:1,side*Half/2,0,Half,Height,
            Papers[face%Papers.Length],pattern:face+wear);
    }

    Spread Bind(RectTransform root, int index, int set)
    {
        var spread = new Spread {root = root};
        spread.left = Rect("Hoja izquierda",root);
        spread.right = Rect("Hoja derecha",root);
        foreach(int side in new[]{-1,1})
        {
            RectTransform page = side < 0 ? spread.left : spread.right;
            Sheet(page,index,side).raycastTarget = true;
        }
        if (set==0)
        {
            var scrap = Rect("Muestrario",spread.right,book?688:660,-388,161,242,9);
            Stock(scrap,8,8,-9,186,265,new Color(0,0,0,.42f));
            Stock(scrap,5,0,0,161,242,Color.white);
            if (!book) Ticket(spread.right,410,-425,9);
            Stock(spread.left,4,book?-716:-698,book?340:77,book?136:181,66,new Color32(209,203,187,219),86);
        }
        else if (set==1)
        {
            Ticket(spread.left,-585,-420,7);
            var proof=Rect("Prueba de tinta",spread.right,618,430,232,139,-8);
            Stock(proof,8,8,-10,265,164,new Color(0,0,0,.38f));
            Stock(proof,9,0,0,232,139,Cream);
            for(int i=0;i<4;i++) Stock(proof,9,-78+i*52,0,49,105,Inks[i]);
            Stock(proof,4,-80,62,130,35,new Color32(214,198,166,230),12);
        }
        else if (set==3)
        {
            // Keep the film below the tags and clear of the ticket on the outer corner.
            var strip=Rect("Negativo",spread.left,-284,-436,147,574,87);
            strip.localScale=Vector3.one*.73f;
            Stock(strip,9,0,0,147,574,Ink);
            for(int i=0;i<4;i++)
            {
                Stock(strip,9,0,209-i*139,101,128,Papers[i]);
                var art=book.artworkButtons[i+2].transform.Find("Sprite recortado - Editable").GetComponent<Image>();
                var negative=Rect("Fotograma",strip,0,209-i*139,122,94,-90).gameObject.AddComponent<Image>();
                negative.sprite=art.sprite;
                negative.color=new Color32(85,61,88,220);
                negative.preserveAspect=true;
                negative.raycastTarget=false;
            }
            for(int i=0;i<20;i++)
                foreach(int edge in new[]{-61,61}) Stock(strip,9,edge,268-i*28,11,15,Cream);
            Stock(strip,4,0,235,190,50,new Color32(206,199,162,210),-3);
        }
        spreads.Add(spread);
        return spread;
    }

    void Ticket(Transform page,float x,float y,float tilt)
    {
        var stub = Rect("Boleto",page,x,y,182,216,tilt);
        Stock(stub,8,7,-9,215,248,new Color(0,0,0,.4f));
        Stock(stub,9,0,0,182,216,Cream);
        Text(stub,book?"SANTIAGO\nBOLETO 094":"SANTIAGO\nBOLETO  /  094",read,19,0,51,165,68,Ink);
        Stock(stub,6,0,-54,155,60,Ink);
        Text(stub,"0 1    9 4    1 7 2",read,14,0,-92,157,18,Ink);
    }

    void Seal(Spread spread)
    {
        // The paper rolls into the binding: everything printed on it darkens too.
        Stock(spread.left,11,-115,0,230,Height,Color.white);
        Stock(spread.right,11,115,0,230,Height,Color.white,180);
        spread.leftShade = Stock(spread.left,10,-Half/2,0,Half,Height,Color.clear);
        spread.rightShade = Stock(spread.right,10,Half/2,0,Half,Height,Color.clear,180);
    }

    void BuildPause()
    {
        paper.Find("BookSurface - Papel y lomo").gameObject.SetActive(false);
        var spread = Bind(Rect("Doble página de pausa",paper),0,0);
        var left = spread.left;
        var right = spread.right;
        var collage = (RectTransform)paper.Find("BlackbookCollage - Recortes editables");
        collage.SetParent(left,false);
        collage.localScale = Vector3.one*.83f;
        collage.anchoredPosition = new Vector2(-22,7);
        // The two prints are loose photos, the original die-cut stickers stay on top.
        foreach (Transform item in collage)
        {
            if (item.name.StartsWith("Pieza ")) item.gameObject.SetActive(false);
        }
        var print = (RectTransform)collage.GetChild(0);
        var neon = (RectTransform)collage.Find("Foto neon - referencia");
        MountPrint(print, -421,242,632,269,-7);
        MountPrint(neon, -401,-203,597,312,6);
        var tag = (RectTransform)collage.Find("FLOWSTATE - tag original");
        tag.SetAsLastSibling();
        tag.localRotation = Quaternion.Euler(0,0,6);
        var note = (RectTransform)collage.Find("Nota margen");
        note.gameObject.SetActive(true);
        var heading = Move("Title",right,358,290,.86f,-4);
        heading.GetComponent<TMP_Text>().color = Ink;
        Move("BlackbookEdition",right,435,402,.8f,0);
        Move("Hint",right,164,-392,.78f,2);
        string[] actions = {"ResumeButton","ControlsButton","MainMenuButton","QuitButton"};
        for(int i=0;i<actions.Length;i++)
        {
            var button = Move(actions[i],right,339+(i%2)*28,130-i*135,.87f,i%2==0?-4:3);
            button.Find("Number").GetComponent<TMP_Text>().text=(i+1).ToString("00");
        }
        Stock(right,4,117,173,116,37,new Color32(233,222,194,212),21);
        Stock(left,4,-531,315,154,39, Cream,13);
        Stock(left,4,-164,-303,132,45, Cream,26);
        // Use the trimmed sprites from the gallery rather than the old atlas
        // regions, which include fragments of the neighbouring tags.
        var gallery=Object.FindFirstObjectByType<QuickGraffitiBook>(FindObjectsInactive.Include);
        if(gallery)
        {
            Sticker(collage,gallery,6,-686,451,333,13);
            Sticker(collage,gallery,2,-799,132,351,58);
            Sticker(collage,gallery,5,-771,-172,338,26);
            Sticker(collage,gallery,4,-604,-496,316,-11);
            Sticker(collage,gallery,10,-201,-469,292,10);
        }
        collage.Find("Pulgar repetido - esquina").gameObject.SetActive(false);
        note.anchoredPosition=new Vector2(-402,-390);
        tag.SetAsLastSibling();
        Seal(spread);
    }

    static void Sticker(Transform parent,QuickGraffitiBook gallery,int index,float x,float y,float width,float tilt)
    {
        if(index>=gallery.artworkButtons.Length) return;
        var source=gallery.artworkButtons[index].transform.Find("Sprite recortado - Editable");
        if(!source || !source.TryGetComponent<Image>(out var art) || !art.sprite) return;
        var size=art.sprite.rect.size;
        var decal=Rect("Sticker "+art.sprite.name,parent,x,y,width,width*size.y/size.x,tilt);
        var image=decal.gameObject.AddComponent<Image>();
        image.sprite=art.sprite;
        image.raycastTarget=false;
        var drop=decal.gameObject.AddComponent<Shadow>();
        drop.effectColor=new Color(0,0,0,.38f);
        drop.effectDistance=new Vector2(4,-5);
    }

    void MountPrint(RectTransform print,float x,float y,float w,float h,float angle)
    {
        var mount = Rect("Copia en papel",print.parent,x,y,w,h,angle);
        mount.SetSiblingIndex(print.GetSiblingIndex());
        Stock(mount,8,8,-12,w*1.14f,h*1.26f,new Color(0,0,0,.49f));
        Stock(mount,9,0,0,w,h,Cream);
        print.SetParent(mount,false);
        print.gameObject.SetActive(true);
        print.localRotation=Quaternion.identity;
        print.anchoredPosition=Vector2.up*9;
        print.sizeDelta=new Vector2(w-24,h-45);
    }

    RectTransform Move(string name, Transform parent,float x,float y,float size,float tilt)
    {
        var t = (RectTransform)paper.Find(name);
        t.SetParent(parent,false);
        t.localScale=Vector3.one*size;
        t.localRotation=Quaternion.Euler(0,0,tilt);
        t.anchoredPosition=new Vector2(x,y);
        return t;
    }

    void BuildCollection()
    {
        foreach(string name in new[]{"Título","Edición","Instrucciones"})
            paper.Find(name).GetComponent<TMP_Text>().enabled=false;
        for(int i=0;i<book.pages.Length;i++) AddPage(i);
        Dock(book.previousButton,"← Anterior",-281,-545,218);
        Dock(book.nextButton,"Siguiente →",281,-545,218);
        Dock(book.closeButton,"[Q] Cerrar",597,-545,200);
        var count=book.pageLabel.rectTransform;
        count.SetParent(tools,false);
        count.anchoredPosition=new Vector2(0,-545);
        book.pageLabel.color=Cream;
        book.pageLabel.font=read;
        book.pageLabel.fontSize=28;
    }

    void Dock(Button button,string caption,float x,float y,float w)
    {
        var r=(RectTransform)button.transform;
        r.SetParent(tools,false);
        r.anchoredPosition=new Vector2(x,y);
        r.sizeDelta=new Vector2(w,56);
        button.image.color=Ink;
        var text=button.GetComponentInChildren<TMP_Text>();
        text.font=read;
        text.fontSize=29;
        text.color=Cream;
        text.text=caption;
    }

    void AddPage(int index)
    {
        var root=(RectTransform)book.pages[index].transform;
        int count=root.childCount;
        int set=book.Content(index);
        var spread=Bind(root,index,set);
        bool gallery=set>=0;
        if(gallery)
        {
            Text(spread.left,"ELIGE TU MARCA",hand,39,-290,357,560,96,Ink,3);
            string caption=set==0?"Colección de calle":set==3?"Formato grande":"Tintas, vol. "+(set+1);
            Text(spread.right,caption,body,50,set==1?271:336,359,535,64,Ink,-2);
            Text(spread.left,"[CLIC] Elegir    [MANTÉN CLIC] Pintar",read,set==1?22:29,set==1?-250:-357,set==3?-319:-400,624,56,Ink);
            Text(spread.right,"[E] Trazo libre",read,set==1?22:29,182,-398,252,56,Ink);
        }
        for(int j=0;j<count;j++)
        {
            var item=(RectTransform)root.GetChild(0);
            int id=set*6+j;
            bool artwork=gallery && item.GetComponent<Button>();
            int side=(artwork ? Spots[id%Spots.Length].x : item.anchoredPosition.x)<0?-1:1;
            var sheet=side<0?spread.left:spread.right;
            item.SetParent(sheet,false);
            if(artwork) MountArtwork(item,side,j/2,id==18,id);
        }
        Paste(spread,set);
        spread.leftRim = MakeRim(spread.left,leftPile,-1,index);
        spread.rightRim = MakeRim(spread.right,rightPile,1,index);
        spread.rightRim.SetAsFirstSibling();
        if(index>0)
        {
            // The right page and the following left page are the same sheet.
            var front=spreads[index-1];
            ReverseRim(front.rightRim,spread.left);
            ReverseRim(spread.leftRim,front.right);
            ReverseRim(front.rightRim,spread.leftRim);
            ReverseRim(spread.leftRim,front.rightRim);
        }
        Seal(spread);
    }

    // Photographs and band stickers. Authors and licences: Resources/UI/Blackbook/CREDITOS.txt
    void Paste(Spread spread,int set)
    {
        var left=spread.left;
        var right=spread.right;
        switch(set)
        {
            case 0:
                Decal(left,"limpbizkit",-712,398,214,9);
                Decal(right,"korn",722,322,176,-9);
                break;
            case 1:
                Decal(left,"slipknot",-694,-248,250,-9);
                Decal(right,"parental",690,-412,196,7);
                break;
            case 2:
                Decal(left,"hedpe",-672,388,272,8);
                Decal(right,"casete",684,-352,232,-13);
                break;
            case -1:
                Plate(left,"estr",-1);
                Plate(right,"duo",1);
                Credit(right,"Estr y cortina en Av. La Paz, Santiago, 2017\nFotos: Rodrigo Fernández, CC BY-SA 4.0",1);
                Decal(left,"boquilla",-700,-316,178,13);
                Decal(right,"mtv",702,112,214,-11);
                break;
            case -2:
                Print(left,"tren",-366,262,530,353,4);
                Print(left,"ny78",-466,-32,580,266,-4);
                Print(left,"vagon",-332,-276,486,324,3);
                Credit(left,"Metro de Nueva York, años 70\nFotos: Erik Calonius y Dan McCoy (NARA);\nAcabashi, CC BY-SA 4.0",-1);
                Plate(right,"wild",1);
                Credit(right,"Wildstyle, Santiago\nFoto: McKay Savage, CC BY 2.0",1);
                Decal(right,"staind",690,-300,262,-82);
                break;
            case -3:
                Photo(left,"dragon_i",-349,0,698,878);
                Photo(right,"dragon_d",349,0,698,878);
                Credit(right,"Calle Eleuterio Ramírez, Santiago, 2017\nFoto: Rodrigo Fernández, CC BY-SA 4.0",1);
                Decal(left,"rundmc",-712,232,186,-8);
                Decal(right,"slipknot",684,-318,290,12);
                break;
            case -4:
                Plate(left,"faya",-1);
                Photo(right,"hosio",366,236,600,400);
                Photo(right,"cekis",366,-184,600,322);
                Text(right,"Hosio, Santiago · Foto: McKay Savage, CC BY 2.0",read,18,366,19,600,26,Ink);
                Text(right,"Cekis, Metro Quinta Normal · Foto: Rodrigo Fernández, CC BY-SA 4.0",read,18,366,-362,600,26,Ink);
                Credit(left,"Faya, Barrio Bellavista\nFoto: Rodrigo Fernández, CC BY-SA 4.0",-1);
                Decal(left,"korn",-706,-300,190,11);
                Decal(right,"mudvayne",694,-22,270,-12);
                break;
            case -5:
                Plate(left,"matiz",-1);
                Credit(left,"Matiz, calle Dardignac, Santiago\nFoto: Rodrigo Fernández, CC BY-SA 4.0",-1);
                Decal(right,"mtv",236,288,300,9);
                Decal(right,"rundmc",520,214,250,-7);
                Decal(right,"limpbizkit",262,54,372,-6);
                Decal(right,"parental",548,-42,300,8);
                Decal(right,"hedpe",270,-128,390,5);
                Decal(right,"korn",600,-272,262,-10);
                Decal(right,"slipknot",268,-306,440,-8);
                Decal(left,"staind",-690,-30,270,14);
                break;
        }
    }

    // Prints share the paper's shader so that they take its grain and its bend.
    void Photo(Transform parent,string name,float x,float y,float w,float h,float angle=0)
    {
        var image=Stock(parent,14,x,y,w,h,Color.white,angle);
        image.texture=Resources.Load<Texture2D>("UI/Blackbook/"+name);
    }

    void Plate(Transform page,string name,int side) => Photo(page,name,side*354,0,690,881);

    void Print(Transform page,string name,float x,float y,float w,float h,float angle)
    {
        Stock(page,8,x+7,y-10,w*1.13f,h*1.17f,new Color(0,0,0,.46f),angle);
        Photo(page,name,x,y,w,h,angle);
    }

    // A paper label over the photograph, at the foot of the page and clear of the gutter.
    void Credit(Transform page,string text,int side)
    {
        const float size=19;
        var lines=text.Split('\n');
        float w=34,h=18+lines.Length*size*1.12f;
        foreach(string line in lines) w=Mathf.Max(w,34+line.Length*size*.5f);
        float x=side*(46+w*.5f),y=-428+h*.5f;
        Stock(page,9,x,y,w,h,Cream,side);
        Text(page,text,read,size,x,y,w,h,Ink,side);
    }

    static void Decal(Transform page,string name,float x,float y,float w,float tilt)
    {
        var art=Resources.Load<Texture2D>("UI/Blackbook/"+name);
        var decal=Rect("Sticker "+name,page,x,y,w,w*art.height/art.width,tilt).gameObject.AddComponent<RawImage>();
        decal.texture=art;
        decal.raycastTarget=false;
        var drop=decal.gameObject.AddComponent<Shadow>();
        drop.effectColor=new Color(0,0,0,.38f);
        drop.effectDistance=new Vector2(4,-5);
    }

    const float EdgeStep = 13;
    const int MaxDepth = 4;

    // Keep the entire band that could be exposed by fanning out the stack.
    // Only passive graphics are needed under a live page.
    RectTransform MakeRim(RectTransform face,RectTransform pile,int side,int index)
    {
        var rim=Rect("Margen de "+face.parent.name,pile);
        Sheet(rim,index,side);
        var print=Rect("Recortes",rim);
        foreach(var part in face.GetComponentsInChildren<Graphic>(true))
        {
            if(!part.enabled || part.raycastTarget || part.color.a<=0 ||
               !(part is RawImage || part is Image)) continue;
            // Selection is live UI, never part of a printed page.
            if(System.Array.IndexOf(book.selectionMarks,part.gameObject)>=0) continue;
            var rt=part.rectTransform;
            var map=face.worldToLocalMatrix*rt.localToWorldMatrix;
            var center=map.MultiplyPoint3x4(rt.rect.center);
            var x=map.MultiplyVector(Vector3.right*rt.rect.width);
            var y=map.MultiplyVector(Vector3.up*rt.rect.height);
            float outer=side*center.x+(Mathf.Abs(x.x)+Mathf.Abs(y.x))*.5f;
            float vertical=Mathf.Abs(center.y)+(Mathf.Abs(x.y)+Mathf.Abs(y.y))*.5f;
            const float allowance=MaxDepth*EdgeStep;
            if(outer<=Half-allowance && vertical<=Height*.5f-allowance) continue;
            var tr=Rect(part.name,print,center.x,center.y,x.magnitude,y.magnitude,
                Mathf.Atan2(x.y,x.x)*Mathf.Rad2Deg);
            Graphic copy;
            if(part is RawImage raw)
            {
                var image=tr.gameObject.AddComponent<RawImage>();
                image.texture=raw.texture;
                image.uvRect=raw.uvRect;
                copy=image;
            }
            else
            {
                var original=(Image)part;
                var image=tr.gameObject.AddComponent<Image>();
                image.sprite=original.overrideSprite;
                image.preserveAspect=original.preserveAspect;
                copy=image;
            }
            copy.raycastTarget=false;
            copy.material=part.material;
            copy.color=part.color;
        }
        rim.gameObject.SetActive(false);
        return rim;
    }

    static void ReverseRim(RectTransform rim,RectTransform destination)
    {
        var original=rim.Find("Recortes");
        if(original.childCount==0) return;
        var back=Object.Instantiate(original,destination,false);
        back.name="Dorso de los recortes";
        back.localScale=new Vector3(-1,1,1);
        back.SetAsFirstSibling();
        // Logos and photographs would read mirrored from behind.
        foreach(var part in back.GetComponentsInChildren<RawImage>())
            if(part.texture) part.gameObject.SetActive(false);
    }

    void StackMargins(int left,int right)
    {
        if(!book) return;
        for(int i=0;i<spreads.Count;i++)
        {
            SetDepth(spreads[i].leftRim,left-i,-1);
            SetDepth(spreads[i].rightRim,i-right,1);
        }
    }

    static void SetDepth(RectTransform rim,int depth,int side)
    {
        rim.gameObject.SetActive(depth>0);
        if(depth<=0) return;
        float offset=Mathf.Min(depth,MaxDepth);
        rim.anchoredPosition=new Vector2(side*offset*EdgeStep,-offset*2);
    }

    // Where each scrap was stuck and how crooked: x, y, degrees. The middle ones hang over the edge of the page.
    static readonly Vector3[] Spots = {
        new(-366,202,-3), new(352,194,4), new(-450,-24,4), new(446,-24,-4), new(-344,-250,-4), new(334,-260,3),
        new(-378,196,-4), new(346,188,3), new(-446,-28,3), new(452,-20,-3), new(-336,-252,-3), new(364,-246,4),
        new(-360,204,4), new(348,190,-3), new(-448,-26,-4), new(444,-22,3), new(-350,-248,3), new(356,-254,-4),
        // La última hoja lleva una pieza grande sola y las dos calcomanías enfrente.
        new(-372,-14,-4), new(330,150,4), new(396,-150,-3) };

    void MountArtwork(RectTransform item,int side,int row,bool large,int id)
    {
        var label=item.Find("Nombre").GetComponent<TMP_Text>();
        var art=(RectTransform)item.Find("Sprite recortado - Editable");
        var mark=(RectTransform)item.Find("Marca de selección");
        bool loose=row==1 || id==5 || id==6 || id==10 || id==11;
        float w=large?574:500;
        float h=large?420:196;
        // Pasted by hand: every scrap sits near its column but none lines up with the next one.
        var spot=Spots[id%Spots.Length];
        float x=spot.x,y=spot.y,tilt=spot.z;
        // The original collage scaled some whole buttons up to 170%. Size only
        // the illustration here so its mount and hit area stay on one leaf.
        item.localScale=Vector3.one;
        item.anchoredPosition=new Vector2(x,y);
        item.sizeDelta=new Vector2(w,h);
        item.localRotation=Quaternion.Euler(0,0,tilt);
        var mount=Rect("Soporte del recorte",item);
        mount.SetAsFirstSibling();
        var drop=Stock(mount,8,6,-8,w*1.15f,h*1.26f,new Color(0,0,0,.37f));
        Color card=id%4==2?new Color32(227,238,245,255):Cream;
        if (loose) card = id%2==0 ? new Color32(237,246,179,255) : new Color32(251,201,225,255);
        Stock(mount,7,0,0,w,h,card,pattern:id+1);
        if (row==1)
            Stock(mount,4,side*(w*.5f-6),18,111,38,Inks[id%Inks.Length],side*82);
        else
            Stock(mount,4,(id%3-1)*132,h*.5f-5,116,30,id%3==0?Inks[0]:new Color32(197,187,155,218),side*9);
        // Middle of the paper that the name leaves free. The small ones stick out over the top, like die-cut stickers.
        art.anchoredPosition=new Vector2(0,large?20:40);
        // Las letras vienen acostadas en la lámina: se enderezan hacia el mismo lado que al pintarlas.
        art.localRotation=Quaternion.Euler(0,0,book.owner.library[id].rotateArtwork?-90:0);
        float longest=Mathf.Max(art.sizeDelta.x,art.sizeDelta.y);
        float shortest=Mathf.Min(art.sizeDelta.x,art.sizeDelta.y);
        float fit=Mathf.Min((w-46)/Mathf.Max(1,longest),(h-(large?80:20))/Mathf.Max(1,shortest));
        art.localScale=Vector3.one*fit*1.08f;
        label.rectTransform.anchoredPosition=new Vector2(0,-h*.5f+22);
        label.rectTransform.sizeDelta=new Vector2(w-12,37);
        label.font=hand;
        label.fontSize=22;
        label.textWrappingMode=TextWrappingModes.NoWrap;
        // La de los títulos no trae barra.
        label.text=label.text.Replace(" / ","  ");
        label.color=Ink;
        mark.anchoredPosition=label.rectTransform.anchoredPosition;
        mark.sizeDelta=new Vector2(w*.85f,34);
        mark.GetComponent<Image>().color=Inks[0];
        // Reveal a sprayed black silhouette and two quick flicks behind the
        // original sticker. Its transparent button remains the sole hit target.
        var splash=Stock(mount,12,0,0,1,1,Color.clear);
        var accent=Stock(mount,13,0,-h*.5f+2,Mathf.Min(340,w*.73f),25,Color.clear,-1);
        item.gameObject.AddComponent<BlackbookHover>().Bind(art,drop,splash,accent,motion);
    }

    public void Open(int index)
    {
        if(book) while(spreads.Count<book.pages.Length) AddPage(spreads.Count);
        Lower();
        folding=false;
        closed=age=0;
        Finish();
        current=index;
        StackMargins(current,current);
        Spread spread=spreads[current];
        spread.root.gameObject.SetActive(true);
        RaiseTools();
        Pose(0);
    }

    public void Turn(int from,int to,int sign)
    {
        while (spreads.Count<book.pages.Length) AddPage(spreads.Count);
        if (dragging && previous==from && current==to)
        {
            // Refresh has selected the new spread. Continue from the pointer position.
            dragging=false;
            spreads[from].root.gameObject.SetActive(true);
            return;
        }
        Finish();
        Lower();
        current=to;
        ResetPage(spreads[to]);
        spreads[to].root.gameObject.SetActive(true);
        if(from==to || motion<.05f || age<.24f)
        {
            StackMargins(current,current);
            return;
        }
        // Each stationary half keeps its pile until the turning sheet lands.
        // At the end of the book the page indices wrap, the gesture does not.
        StackMargins(sign>0 ? from : to,sign>0 ? to : from);
        age=Mathf.Max(age,.7f);
        Pose(1);
        previous=from;
        direction=sign;
        turn=0;
        spreads[from].root.gameObject.SetActive(true);
        spreads[from].root.SetAsLastSibling();
        RaiseTools();
        Flip();
    }

    public void Drag(Vector2 delta)
    {
        if (!book || folding || age<.55f || motion<.05f || spreads.Count<2) return;
        if (!dragging)
        {
            if (previous>=0 || Mathf.Abs(delta.x)<=Mathf.Max(8,Mathf.Abs(delta.y))) return;
            int step=delta.x<0?1:-1;
            Turn(current,(current+step+spreads.Count)%spreads.Count,step);
            dragging=true;
        }
        float width=Half*paper.localScale.x*canvas.scaleFactor;
        turn=Mathf.Clamp(-direction*delta.x/width,0,.99f);
        Flip();
    }

    public void Release(Vector2 delta)
    {
        if (dragging)
        {
            if (turn>.19f) book.ChangePage(direction);
            else
            {
                dragging=false;
                rewinding=true;
            }
        }
        else if (previous<0 && Mathf.Abs(delta.x)>Mathf.Max(Screen.width*.055f,Mathf.Abs(delta.y)))
            book.ChangePage(delta.x<0?1:-1);
    }

    void Finish()
    {
        if(previous<0) return;
        Lower();
        if (rewinding || dragging) (current,previous)=(previous,current);
        rewinding=dragging=false;
        ResetPage(spreads[previous]);
        ResetPage(spreads[current]);
        spreads[previous].root.gameObject.SetActive(false);
        previous=-1;
        StackMargins(current,current);
    }

    static void ResetPage(Spread spread)
    {
        spread.left.gameObject.SetActive(true);
        spread.right.gameObject.SetActive(true);
        spread.leftShade.color=spread.rightShade.color=Color.clear;
    }

    void Flip()
    {
        var outgoing=spreads[previous];
        var incoming=spreads[current];
        bool forward=direction>0;
        var front=forward?outgoing.right:outgoing.left;
        var back=forward?incoming.left:incoming.right;
        var frontShade=forward?outgoing.rightShade:outgoing.leftShade;
        var backShade=forward?incoming.leftShade:incoming.rightShade;
        float u=Mathf.SmoothStep(0,1,turn);
        if(u<.5f)
        {
            if(!front.gameObject.activeSelf)
            {
                front.gameObject.SetActive(true);
                outgoing.root.SetAsLastSibling();
                RaiseTools();
            }
            back.gameObject.SetActive(false);
            Hinge(front,180*u*direction,frontShade);
        }
        else
        {
            if(front.gameObject.activeSelf)
            {
                front.gameObject.SetActive(false);
                back.gameObject.SetActive(true);
                incoming.root.SetAsLastSibling();
                RaiseTools();
            }
            Hinge(back,-180*(1-u)*direction,backShade);
        }
        if(turn>=1 || (rewinding && turn<=0)) Finish();
    }

    void Lower()
    {
        if (!moving) return;
        foreach (var curl in curls[moving]) curl.Pose(0);
        moving.SetParent(home,false);
        moving.SetSiblingIndex(slot);
        moving=null;
        cast.color=Color.clear;
    }

    void Hinge(RectTransform leaf,float angle,RawImage shade)
    {
        float bend=Mathf.Sin(Mathf.Abs(angle)*Mathf.Deg2Rad);
        if(shade) shade.color=new Color(.035f,.023f,.046f,.44f*bend);
        if(moving!=leaf || bend<.015f) Lower();
        if(bend<.015f) return;
        if (!moving)
        {
            moving=leaf;
            home=leaf.parent;
            slot=leaf.GetSiblingIndex();
            leaf.SetParent(raised,false);
            if(!curls.ContainsKey(leaf))
            {
                var layers=new List<BlackbookCurl>();
                foreach(var part in leaf.GetComponentsInChildren<Graphic>(true))
                {
                    if(part is TMP_SubMeshUI) continue;
                    var curl=part.gameObject.AddComponent<BlackbookCurl>();
                    curl.Bind(leaf);
                    layers.Add(curl);
                }
                curls.Add(leaf,layers.ToArray());
            }
        }
        foreach(var curl in curls[leaf]) curl.Pose(angle);
        float width=Half*Mathf.Cos(angle*Mathf.Deg2Rad);
        cast.rectTransform.sizeDelta=new Vector2(width+143*bend,Height+100);
        cast.rectTransform.anchoredPosition=new Vector2(Mathf.Sign(angle)*(width*.5f+31*bend),-22*bend);
        cast.color=new Color(.018f,.014f,.032f,.42f*bend);
    }

    public void Close()
    {
        Finish();
        folding=true;
        closed=0;
    }

    public bool Tick(float delta,CanvasGroup group)
    {
        if(!folding) age+=delta;
        if(folding) closed+=delta;
        float t=Mathf.Clamp01((age-.09f)/.61f)*(1-Mathf.Clamp01(closed/CloseSeconds));
        if(motion<.05f) t=1;
        group.alpha=folding ? Mathf.Clamp01((CloseSeconds-closed)/.1f) : Mathf.Clamp01(age/.09f);
        if(previous>=0 && !dragging)
        {
            turn=Mathf.MoveTowards(turn,rewinding?0:1,delta/.66f);
            Flip();
        }
        group.interactable=!folding && t>.68f && previous<0;
        Pose(Mathf.SmoothStep(0,1,t));
        return folding && closed>=CloseSeconds;
    }

    void Pose(float open)
    {
        float scale=Mathf.Min(Screen.width/(book?1850f:1710f),Screen.height/1210f)/canvas.scaleFactor;
        float drift=motion*Mathf.Sin(Time.unscaledTime*1.36f);
        paper.localScale=Vector3.one*scale;
        paper.anchoredPosition=new Vector2(-360*(1-open)*scale, (book?13:0)+drift*2);
        paper.localRotation=Quaternion.Euler(0,0,motion*(open-1)*4+drift*.16f);
        if(previous>=0)
        {
            toolGroup.alpha=1-Mathf.SmoothStep(0,1,Mathf.Min(turn,1-turn)*4);
            return;
        }
        toolGroup.alpha=Mathf.Clamp01((open-.82f)/.18f);
        var spread=spreads[current];
        leftPile.gameObject.SetActive(open>=.5f);
        cover.gameObject.SetActive(open<.5f);
        spread.left.gameObject.SetActive(open>=.5f);
        if(open<.5f) Hinge(cover,180*open,null);
        else Hinge(spread.left,-180*(1-open),spread.leftShade);
    }

    static RectTransform Rect(string name,Transform parent,float x=0,float y=0,float w=1700,float h=1040,float angle=0)
    {
        var tr=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
        tr.gameObject.layer=parent.gameObject.layer;
        tr.SetParent(parent,false);
        tr.sizeDelta=new Vector2(w,h);
        tr.anchoredPosition=new Vector2(x,y);
        tr.localRotation=Quaternion.Euler(0,0,angle);
        return tr;
    }

    RawImage Stock(Transform parent,int kind,float x,float y,float w,float h,Color color,float angle=0,int pattern=0)
    {
        var image=Rect("Recorte "+kind,parent,x,y,w,h,angle).gameObject.AddComponent<RawImage>();
        image.raycastTarget=false;
        image.material=stock;
        image.uvRect=new Rect(kind+.0001f,pattern+.0001f,.9998f,.9998f);
        image.color=color;
        return image;
    }

    static void Text(Transform parent,string text,TMP_FontAsset font,float size,float x,float y,float w,float h,Color color,float angle=0)
    {
        var label=Rect(text,parent,x,y,w,h,angle).gameObject.AddComponent<TextMeshProUGUI>();
        label.raycastTarget=false;
        label.text=text;
        label.font=font;
        label.fontSize=size;
        label.color=color;
        label.alignment=TextAlignmentOptions.Center;
        label.textWrappingMode=TextWrappingModes.NoWrap;
    }
}
