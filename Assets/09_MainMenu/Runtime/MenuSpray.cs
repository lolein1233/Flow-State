using UnityEngine;
namespace FlowState.Menu
{
    public sealed class MenuSpray : MonoBehaviour
    {
        public ParticleSystem mist;
        public Transform nozzle;
        public GraffitiMenuPainter painter;
        float until;
        public void Fire(MenuOptionData option)
        {
            var main=mist.main;var cloud=Color.Lerp(option.accentColor,Color.white,.25f);cloud.a=.5f;main.startColor=cloud;
            // Up close, at the wall, the cloud has to show around the nozzle.
            main.startSize=new ParticleSystem.MinMaxCurve(.2f,.75f);
            var cone=mist.shape;cone.angle=26;
            var emission=mist.emission;emission.rateOverTime=420*option.pressure;
            until=Time.unscaledTime+option.sprayDuration;mist.Play();
        }
        void LateUpdate()
        {
            if(Time.unscaledTime>=until){ if(mist.isEmitting)mist.Stop(true,ParticleSystemStopBehavior.StopEmitting);return; }
            transform.position=nozzle.position;
            Vector3 delta=painter.SprayTarget-transform.position;
            if(delta.sqrMagnitude>.001f)transform.rotation=Quaternion.LookRotation(delta);
            var main=mist.main; main.startSpeed=new ParticleSystem.MinMaxCurve(delta.magnitude*2,delta.magnitude*4);main.startLifetime=.42f;
        }
        void OnDisable(){mist.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);}
    }
}
