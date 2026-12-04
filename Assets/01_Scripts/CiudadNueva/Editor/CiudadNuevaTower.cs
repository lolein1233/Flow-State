using UnityEngine;

public static partial class CiudadNuevaLayout
{
    const float WorkHeight=183.35f;
    static void BuildTower()
    {
        zone=zones[5];
        var approach=P(-221.5f,35.22f,-1153.5f);
        Stairs("Escalera de acceso desde las gradas",approach,P(-221.5f,48.15f,-1184.8f),4.6f);
        Volume("CN_A03_TowerPerimeter",approach+P(0,-.4f,-3),P(9,9,10));
        Check("CN_A03_TowerPerimeter",approach+P(0,0,1.2f),180);
        Label("MANTENCIÓN  /  ESCALA NORTE",approach+P(0,3.0f,1),.55f,9);
        Deck("Enlace del acceso norte",P(-218.5f,48.15f,-1186.83f),8.4f,4.06f);
        const int flights=12; const float low=48.15f; const float west=-212.1f,east=-174.1f;
        float rise=(WorkHeight-low)/flights;
        for(int i=0;i<=flights;i++){
            bool left=(i%2)==0;
            float x=left?west:east;float y=low+i*rise;
            Deck("Descanso "+i,P(x+(left?-1.95f:1.95f),y,-1181.75f),5.2f,11.3f);
            if(i==flights)break;
            float flightZ=left?-1184.8f:-1178.7f;
            Stairs("Escalera de fachada "+(i+1),P(x,y,flightZ),P(left?east:west,y+rise,flightZ),4.5f);
            if(left && i<flights-1){
                Ladder("Ascenso técnico "+i,P(west-4.65f,y,-1187.36f),rise*2,2.8f);
                Deck("Cornisa de agarre "+i,P(west-4.7f,y,-1186.1f),4.3f,2.7f);
            }
            if(i%2==1){
                Beam("Anclaje a fachada",P(east+1.7f,y-.8f,-1185),P(east+1.7f,y-1,-1203.5f),.8f,.9f,"BLK_Metal");
                Box("Numeración de galería",P(east+4.05f,y+1.05f,-1180.3f),P(.25f,2.1f,2.8f),"BLK_Oxido");
                Label((i+1).ToString("00"),P(east+3.89f,y+1.25f,-1180.3f),.65f,2.7f,90);
            }
        }
        // A broader mid-level gallery for recovery, evidence and bypassable vault practice.
        float mid=low+6*rise;
        Deck("Galería de inspección",P(-216.1f,mid,-1190),9,8);
        Volume("CN_A03_LandingCheckpoint",P(-214.25f,mid-.1f,-1181.7f),P(6.3f,5.2f,12));
        Check("CN_A03_LandingCheckpoint",P(-214.2f,mid+.04f,-1182),0);
        Box("CN_A03_WhitewashedTags",P(-218.2f,mid+1.65f,-1192.2f),P(4.1f,3.3f,.22f),"BLK_Concreto");
        Label("CAPA  02",P(-218.2f,mid+2,-1192.04f),.38f,4,180,true);
        Box("CN_A03_CiudadClaraEvidence",P(-214.3f,mid+.66f,-1191.6f),P(2,1.32f,1.2f),"BLK_Madera");
        Label("C. CLARA  ·  CAL",P(-214.3f,mid+.83f,-1190.96f),.23f,2.2f);
        Box("Obstáculo de vault",P(-215.8f,mid+.44f,-1187.7f),P(2.1f,.88f,.7f),"BLK_Madera");
        zone=zones[6];
        Deck("Pasarela de mantenimiento",P(-192.38f,WorkHeight,-1192.1f),47,10.8f);
        Deck("Vestíbulo poniente",P(-214,WorkHeight,-1187.1f),5.6f,5.2f);
        Volume("CN_A03_UpperPlatform",P(-192.3f,WorkHeight-.3f,-1192),P(49,5.8f,12.4f));
        Check("CN_A03_BillboardReached",P(-211.4f,WorkHeight+.06f,-1191.0f),165);
        Check("CN_A05_PreEncounterCheckpoint",P(-190,WorkHeight+.06f,-1191),90);
        const float z=-1197.47f;
        Panel("CN_A04_RielMainSurface",P(-191.6f,WorkHeight+2.58f,z),16,5.2f,"BLK_Oxido");
        Panel("CN_A04_RespectSideSurface",P(-205.6f,WorkHeight+2.58f,z),11.4f,5.2f,"BLK_Madera");
        Panel("CN_A04_ExposeWhiteStrip",P(-176.6f,WorkHeight+2.58f,z),12.7f,5.2f,"BLK_Concreto");
        Label("R I E L",P(-191.6f,WorkHeight+2.61f,z+.125f),3.8f,15,180,true,new Color(.23f,.055f,.20f));
        Label("R I E L",P(-191.4f,WorkHeight+2.78f,z+.136f),3.55f,15,180,true,new Color(.97f,.73f,.32f));
        Label("SANTIAGO   •   93",P(-191,WorkHeight+.76f,z+.145f),.52f,6);
        Label("FS  //",P(-177,WorkHeight+2.1f,z+.14f),1.7f,8,180,true,new Color(.3f,.29f,.28f));
        Box("CN_A04_FalseSignatureInspection",P(-171.2f,WorkHeight+.90f,-1195.9f),P(1.15f,1.8f,.7f),"BLK_Madera");
        Box("CN_A04_ArtworkConfirmation",P(-201.2f,WorkHeight+1.04f,-1188.6f),P(2,2.08f,.64f),"BLK_Oxido");
        Label("FIRMAR\nLA OBRA",P(-201.2f,WorkHeight+1.18f,-1188.96f),.34f,2,0);
        Label("FIRMAR\nLA OBRA",P(-201.2f,WorkHeight+1.18f,-1188.25f),.34f,2);
        // A second descent joins the next flight, outside the work area.
        Stairs("Salida de servicio",P(-157.6f,WorkHeight-rise,-1185),P(-157.6f,WorkHeight,-1210.8f),3.1f);
        Deck("Paso lateral del cartel",P(-151.1f,WorkHeight,-1200.7f),3.8f,22.9f);
        Deck("Cruce lateral",P(-154.4f,WorkHeight,-1212.59f),9.9f,3.6f);
        Deck("Enlace este superior",P(-160,WorkHeight,-1192.1f),18.9f,4.8f);
        Deck("Enlace este inferior",P(-164.4f,WorkHeight-rise,-1183.4f),16.3f,3.3f);
        zone=zones[7];
        Person("CN_A05_RielEntry_01",P(-151.0f,WorkHeight+.05f,-1205.4f),0,null);
        Person("CN_A05_RielEntry_02",P(-151.1f,WorkHeight+.05f,-1209.7f),0,null);
        var path=new[]{P(-151.1f,WorkHeight,-1209.7f),P(-151.1f,WorkHeight,-1192.1f),
            P(-173,WorkHeight,-1192.1f),P(-192,WorkHeight,-1192.1f),P(-211.8f,WorkHeight,-1192.1f),
            P(-214,WorkHeight,-1180.2f),P(-211.9f,WorkHeight,-1178.7f),P(-174.1f,WorkHeight-rise,-1178.7f)};
        for(int i=0;i<path.Length;i++)Node("Camino_RIEL_"+i.ToString("00"),zone,path[i]);
    }

    static void BuildFinale()
    {
        zone=zones[8];
        // East side of the square faces the bridge. Murals at the kiosk and here are distinct.
        Box("Mural de los oficios",P(-176.2f,38.11f,-1168.0f),P(14.8f,5.76f,.46f),"BLK_Oxido");
        Label("EL BARRIO",P(-176.2f,38.7f,-1167.72f),2.0f,13.8f,180,true);
        Label("SE HACE A MANO  /  RIEL 93",P(-176.2f,36.56f,-1167.72f),.61f,13.8f);
        Box("CN_A06_MuralErasure",P(-176.2f,38.11f,-1167.6f),P(14.89f,5.76f,.13f),"BLK_Concreto",null,false);
        var operation=Node("CN_A06_CleanupOperation",zone,Vector3.zero);
        zone=operation;
        Person("CN_A06_ValdesArrival",P(-171.4f,35.23f,-1161.8f),-38,"DIRECTOR VALDÉS");
        Person("Cuadrilla • Rosa",P(-179.9f,35.23f,-1166.25f),180,null);
        Person("Cuadrilla • Ramón",P(-173.4f,35.23f,-1166.25f),180,null);
        Person("Inspector con radio",P(-167.4f,35.2f,-1163),-82,null);
        Person("CN_A06_RielReaction",P(-181.4f,35.21f,-1160.4f),150,"RIEL  /  PIPA");
        for(int i=0;i<2;i++){
            float x=i==0?-179.9f:-173.4f;
            var handle=Node("Rodillo "+i,operation,P(x,37,-1166.9f));
            Box("Mango",P(x,37.1f,-1166.94f),P(.09f,2,.09f),"BLK_Madera",handle,false);
            Box("Rodillo de cal",P(x,38.08f,-1167.31f),P(1.05f,.29f,.33f),"BLK_Concreto",handle,false);
        }
        var van=Node("Furgón municipal",operation,P(-153,35.27f,-1156));
        Box("Carrocería",van.position+P(0,1.67f,0),P(3.0f,2.7f,5.8f),"BLK_Concreto",van);
        Box("Cabina",van.position+P(0,1.22f,3.6f),P(3,1.6f,1.55f),"BLK_Concreto",van);
        Box("Parabrisas",van.position+P(0,2.24f,2.94f),P(2.69f,.87f,.18f),"BLK_Vidrio",van,false);
        foreach(float x in new[]{-1.48f,1.48f})foreach(float z in new[]{-1.75f,2.25f}){
            var tire=GameObject.CreatePrimitive(PrimitiveType.Cylinder);tire.name="Rueda";
            tire.transform.SetParent(van,false);tire.transform.localPosition=P(x,.63f,z);
            tire.transform.localScale=P(1.23f,.16f,1.23f);tire.transform.rotation=Quaternion.Euler(0,0,90);
            tire.GetComponent<Renderer>().sharedMaterial=mats["BLK_Metal"];
        }
        Label("CIUDAD CLARA",van.position+P(-1.52f,1.83f,0),.45f,5,90,false,null,van);
        zone=zones[9];var shot=Node("CN_A06_FinalShot",zone,P(-132,158,-980));
        shot.LookAt(P(-185,130,-1180));
        Node("CN_A06_ObservationPoint",zone,P(-181.5f,35.22f,-1152.8f));
    }
}

