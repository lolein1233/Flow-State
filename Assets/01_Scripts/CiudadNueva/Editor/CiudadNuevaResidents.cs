using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using TMPro;

public static partial class CiudadNuevaLayout
{
    static void DressResidents(CiudadNuevaWorld world)
    {
        var city=GameObject.Find("Escenario_MejoradoFase1");
        PrepareMaterials(city);
        var plates=new List<Transform>();
        foreach(var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
            var visual=skin.transform;
            while(visual && visual.name!="Modelo provisional")visual=visual.parent;
            if(!visual)continue;
            var actor=visual.parent;
            var name=actor.name;
            var slots=skin.sharedMaterials;
            string torso="BLK_Madera",pants="BLK_Metal",cap="BLK_Oxido";
            if(name.Contains("Riel")||name.Contains("RIEL")){torso="BLK_BanderaAzul";pants="BLK_ConcretoOsc";cap="BLK_Metal";}
            else if(name.StartsWith("Cuadrilla")){torso="BLK_Concreto";pants="BLK_BanderaAzul";cap="BLK_Seguridad";}
            else if(name.Contains("Valdes")||name.StartsWith("Inspector")){torso="BLK_ConcretoOsc";pants="BLK_ConcretoOsc";cap="BLK_Concreto";}
            else if(name.Contains("Nina")||name.Contains("Neighbor")){torso="BLK_Lona";pants="BLK_Metal";cap="BLK_Concreto";}
            // Slot indices come from manolo@Happy Idle: trousers, torso and cap. Keep all face and hand textures.
            if(slots.Length==9){slots[0]=mats[pants];slots[3]=mats[torso];slots[6]=mats[cap];skin.sharedMaterials=slots;PrefabUtility.RecordPrefabInstancePropertyModifications(skin);}
            var label=actor.Cast<Transform>().FirstOrDefault(t=>t.GetComponent<TextMeshPro>());
            if(label)plates.Add(label);
        }
        world.nameplates=plates.ToArray();
    }
}

