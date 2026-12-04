using UnityEngine;

public static partial class CiudadNuevaLayout
{
    static void BuildStreet()
    {
        zone=zones[1];
        // Workshop lean-to uses the south face of the low shop Cube.098.
        var slab=P(-240.07f,35.42f,-1092.8f);
        Deck("Piso del taller",slab,13.6f,9.4f,"BLK_Concreto");
        Box("Cubierta de zinc",slab+P(0,5,0),P(14,.28f,9.7f),"BLK_Metal");
        foreach(float x in new[]{-246.7f,-233.44f}){
            Box("Medianera",P(x,37.83f,x<-240?-1089.9f:-1092.8f),P(.25f,4.8f,x<-240?3.6f:9.4f),"BLK_Concreto");
            Box("Marco de la cortina",P(x,37.83f,-1097.35f),P(.36f,4.8f,.4f),"BLK_Oxido");
        }
        Box("Testero",P(-240.07f,37.83f,-1088.20f),P(13.6f,4.8f,.24f),"BLK_Concreto");
        Box("Dintel",P(-240.07f,39.78f,-1097.46f),P(13.6f,1,.24f),"BLK_Oxido");
        Label("TALLER  •  LOS MUROS HABLAN",P(-240.07f,39.77f,-1097.60f),.68f,13,0);
        Label("AEROSOLES  /  REPARACIONES",P(-240.07f,39.68f,-1088.40f),.56f,12,0);
        Check("CN_A01_Checkpoint",P(-240,35.44f,-1095.8f),0);
        Volume("CN_A01_IntroTrigger",slab-P(0,.05f,0),P(13.8f,5,9.5f));
        Volume("CN_A01_BaseExit",P(-247.8f,34.9f,-1093.7f),P(2.1f,5,7.2f));
        Person("CN_A01_LataInteraction",P(-240.1f,35.44f,-1090.3f),180,"LATA");
        Person("CN_A01_NinaInteraction",P(-244.5f,35.44f,-1092.4f),120,"NINA");
        Box("CN_A01_PaintSupplies",P(-235.9f,36.1f,-1090.1f),P(3.6f,1.36f,1.4f),"BLK_Madera");
        for(int i=0;i<5;i++){
            var can=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            can.name="Lata de reserva";can.transform.SetParent(zone,false);can.transform.position=P(-237.1f+i*.48f,37.10f,-1090.12f);
            can.transform.localScale=P(.25f,.32f,.25f);
            can.GetComponent<Renderer>().sharedMaterial=mats[new[]{"BLK_Oxido","BLK_Escalable","BLK_BanderaAzul","BLK_Graffiti_Spots","BLK_Concreto"}[i]];
            Object.DestroyImmediate(can.GetComponent<Collider>());
        }
        var practice=Panel("CN_A01_PracticeWall",P(-233.67f,37.42f,-1094.1f),4.8f,3.4f,"BLK_Concreto");
        practice.rotation=Quaternion.Euler(0,-90,0);
        Box("CN_A01_NotebookMap",P(-245.3f,36.2f,-1089.6f),P(1.9f,1.5f,1),"BLK_Madera");
        Label("PLANO DEL BARRIO",P(-245.3f,36.66f,-1090.12f),.20f,2,0);

        zone=zones[2];
        Volume("CN_A02_PlazaEntered",P(-199.73f,34.9f,-1129.47f),P(50,7,40));
        Person("CN_A02_KioskInteraction",P(-199.6f,35.22f,-1148.7f),0,"QUIOSCO");
        Person("CN_A02_NeighborDialogue",P(-211.6f,35.22f,-1146.8f),30,"ELIANA");
        Box("CN_A02_MuralInspection",P(-212.9f,37.0f,-1149.1f),P(7.6f,3.6f,.36f),"BLK_Concreto");
        Label("JUNTA DE VECINOS",P(-212.9f,38.15f,-1148.89f),.48f,7);
        Label("aquí había un jardín",P(-212.2f,36.60f,-1148.88f),.45f,6,180,true,new Color(.33f,.32f,.28f));
        Panel("CN_A02_PlazaLibre",P(-224,37.2f,-1150),6,3.5f,"BLK_Madera");
        Volume("CN_A06_PlazaReturn",P(-201,34.9f,-1154),P(60,7,31));
        Check("CN_A06_PlazaReturn",P(-203.4f,35.23f,-1144.2f),180);
        Check("CN_A06_MissionCompleted",P(-240,35.44f,-1095.8f),0);
    }

    static void BuildRooftops()
    {
        zone=zones[3];
        // The stepped south face of E1.001 rises first to 43.8 and then to 65.7.
        Stairs("Escalera del patio",P(-241,35.32f,-1022),P(-241,43.95f,-1002),3.4f);
        Deck("Marquesina de acceso",P(-237.5f,43.95f,-1000.4f),10.5f,4.1f);
        Ladder("Escala de azotea",P(-230.2f,43.90f,-997.9f),22.25f,2.9f);
        // This ladder faces south; the solid rear face works from the approach ledge.
        Deck("Desembarco azotea",P(-230.2f,66.17f,-996.4f),4.6f,3.5f);
        Deck("Primera cornisa",P(-224.5f,65.94f,-997.0f),4.6f,3.5f);
        Deck("Galería del aljibe",P(-224.7f,66,-988.4f),5.4f,13.2f);
        Volume("CN_A02_RooftopAccess",P(-230,64.9f,-991),P(24,6.4f,17));
        Person("CN_A02_FirstTagStart",P(-225.2f,66.04f,-987),180,"TILO");
        Panel("CN_A02_FirstTagSurface",P(-228.5f,67.83f,-982.9f),5.8f,3.6f,"BLK_Madera");
        Label("ALJIBE  /  PASO DE CUBIERTA",P(-230,69.95f,-982.78f),.39f,8);
        Volume("CN_A02_SecretRouteDiscovery",P(-223.5f,65.8f,-983.2f),P(4.8f,4.8f,4.5f));
        Box("CN_A02_RoofClue",P(-224.5f,67.0f,-981.9f),P(1.5f,2,.25f),"BLK_Oxido");
        Label("ORDEN 43",P(-224.5f,67.28f,-982.08f),.24f,2,0);
        // Street crossing/alternative descent on the adjacent block.
        Deck("Pasarela entre fachadas",P(-215.6f,65.8f,-989.8f),13.8f,3.6f);
        Deck("Recepción del salto",P(-202.9f,65.6f,-989.8f),8.7f,4.2f);
        Ladder("Bajada lateral",P(-199.1f,35.3f,-1034.7f),30.4f,3);
        Deck("Galería de retorno a la calle",P(-199.2f,65.72f,-1012.15f),3.9f,45.3f);
        Label("AZOTEAS  /  ACCESO AL ALJIBE",P(-241,38,-1022.5f),.53f,10,0);
    }

    static void BuildService()
    {
        zone=zones[4];
        // The west retaining wall has a rail at 37.92. Both crossings clear it from the street.
        Stairs("Entrada desde el puente norte",P(-112.5f,35.05f,-1093.6f),P(-102.5f,39.0f,-1093.6f),3.6f);
        Deck("Paso sobre la baranda norte",P(-93.5f,39.0f,-1093.6f),17f,5.4f);
        Stairs("Gradas al borde bajo",P(-86.6f,16.04f,-1141),P(-86.6f,39.0f,-1096),3.8f);
        Deck("Andén del canal",P(-83.8f,16.06f,-1133.5f),11.9f,150);
        Volume("CN_A02_ServiceRoadAccess",P(-84,15.6f,-1122),P(15,7,87));
        Box("CN_A02_MaterialBoxPickup",P(-83.6f,16.77f,-1081.3f),P(1.7f,1.4f,1.3f),"BLK_Madera");
        Label("QUIOSCO",P(-83.6f,16.80f,-1082),.29f,2,0);
        Panel("CN_A02_ServiceTag",P(-84.5f,17.9f,-1085.8f),7.3f,3.6f,"BLK_Oxido");
        Label("R I E L",P(-84.5f,18.1f,-1085.68f),.98f,6,180,true);
        Person("CN_A02_RielTerritory",P(-80.9f,16.08f,-1090.0f),180,"RIEL");
        Stairs("Retorno sur",P(-86.5f,16.04f,-1159),P(-86.5f,39,-1205),3.8f);
        Deck("Paso sobre la baranda sur",P(-93.6f,39,-1207.43f),17.8f,4.54f);
        Stairs("Salida al perímetro",P(-115.5f,35.02f,-1206.8f),P(-103.5f,39,-1206.8f),3.6f);
        // Side lane gate is optional; the main quay remains open. Latch faces its inner (south) side.
        Deck("Paso auxiliar",P(-78,16.12f,-1139),4.2f,32);
        foreach(float x in new[]{-80.1f,-75.9f})
            Box("Cierre de la vía",P(x,17.66f,-1139),P(.2f,3.1f,31.8f),"BLK_Metal");
        Box("CN_A03_ServiceGate",P(-78,17.68f,-1123.3f),P(4.3f,3.2f,.24f),"BLK_Metal");
        Box("CN_A03_ServiceLatch",P(-76.5f,17.36f,-1123.55f),P(.76f,.48f,.26f),"BLK_Escalable");
        Label("ACCESO DE SERVICIO",P(-86.7f,40.7f,-1093.4f),.48f,10);
    }
}

