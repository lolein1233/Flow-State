using System;
using UnityEngine;
namespace FlowState.Menu
{
    [Serializable]
    public struct MenuStroke
    {
        public int option;
        public Vector4 rect;
        public float angle, seed;
    }

    // Continuous candidate scoring: old coverage matters, without visible slots.
    public sealed class GraffitiPlacement
    {
        readonly float[] density=new float[18*10];
        readonly System.Random random;
        Vector2 previous=new Vector2(.27f,.22f);
        public GraffitiPlacement(int seed) { random=new System.Random(seed); }
        float Next(float min,float max) => Mathf.Lerp(min,max,(float)random.NextDouble());
        public MenuStroke Next(int option)
        {
            Vector2 best=previous; float bestScore=float.NegativeInfinity;
            for(int i=0;i<24;i++)
            {
                // Lower-left band: under the logo, left of the can.
                var p=new Vector2(Next(.26f,.285f),Next(.20f,.24f));
                int x=Mathf.Clamp((int)(p.x*18),0,17), y=Mathf.Clamp((int)(p.y*10),0,9);
                float score=-density[y*18+x]+Mathf.Min(Vector2.Distance(p,previous),.14f)*3+Next(0,.15f);
                if(score>bestScore){bestScore=score;best=p;}
            }
            for(int y=0;y<10;y++)for(int x=0;x<18;x++)
            {
                int n=y*18+x;
                float distance=Vector2.Distance(new Vector2((x+.5f)/18,(y+.5f)/10),best);
                density[n]=density[n]*.965f+Mathf.Max(0,1-distance/.23f);
            }
            previous=best;
            return new MenuStroke {option=option,rect=new Vector4(best.x,best.y,Next(.36f,.39f),Next(.185f,.21f)),angle=Next(-.095f,.095f),seed=Next(1,10000)};
        }
        public static int Wrap(int index,int count) => count<=0?0:((index%count)+count)%count;
    }
}
