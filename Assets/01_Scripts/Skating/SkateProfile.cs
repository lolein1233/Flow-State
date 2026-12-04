using System;
using UnityEngine;

namespace Flowstate.Skating
{
    public enum BoardBehaviour { Flowstate, BombRush, Shopify }
    [Serializable]
    public sealed class SkateboardTuning
    {
        public const int Frequency = 60;
        internal const int ShopifyFrequency = 50;
        [Min(0f)] public float rideSpeed = 9f, slowSpeed = 5f, boostSpeed = 15.6f, grindSpeed = 11.2f;
        [Min(0f)] public float groundAcceleration = 11.5f, groundDeceleration = 11f;
        [Min(0f)] public float coastDeceleration = 2.8f;
        [Min(0f)] public float airAcceleration = 7.5f, airDeceleration = 2f;
        [Min(0f)] public float turnAtRest = 25f, turnAtSpeed = 3.1f, turnInAir = 1.22f;
        [Min(0f)] public float jumpSpeed = 8f, gravity = 14.5f, terminalSpeed = 14.5f;
        [Min(0f)] public float grindJumpBonus = 1.5f, wallJumpBonus = 2f;
        [Min(0f)] public float grindAcceleration = 8f, grindSlowDeceleration = 10f, grindFastDeceleration = 2.9f;
        [Min(0f)] public float slideSlowDeceleration = 1.7f, slideFastDeceleration = 0.4f;
    }

    [CreateAssetMenu(menuName = "FLOWSTATE/Skating Profile")]
    public sealed class SkateProfile : ScriptableObject
    {
        [Tooltip("Provisional length scale for the lab. The reference's absolute scale is unknown.")]
        [Min(0.001f)] public float unityUnitsPerSourceUnit = 0.1f;
        public LayerMask solidLayers = ~0;
        [Min(0.01f)] public float groundProbe = 0.22f;
        [Min(0.01f)] public float railCatchRadius = 0.42f;
        [Min(0.01f)] public float wallReach = 0.36f;
        [Range(0f, 90f)] public float railEntryAngle = 45f;
        [Min(0f)] public float minimumGrindSpeed = 0.45f;
        [Min(0f)] public float minimumWallSpeed = 0.8f;
        [Range(0f, 1f)] public float sideCollisionRetention = 0.5f;
        public KeyCode propulsionKey = KeyCode.E;
        public KeyCode trickKey = KeyCode.T;
        public KeyCode threeSixtyFlipKey = KeyCode.Y;
        public KeyCode exitSurfaceKey = KeyCode.LeftControl;
        public bool useBoardTuning;
        public BoardBehaviour boardBehaviour;
        public bool IsFlowstateBoard => useBoardTuning && boardBehaviour == BoardBehaviour.Flowstate;
        public bool UsesRelativeSteering => useBoardTuning && boardBehaviour != BoardBehaviour.BombRush;
        public SkateboardTuning boardTuning = new SkateboardTuning();

        public float Scale => Mathf.Max(0.001f, unityUnitsPerSourceUnit);
        public int TickRate => !useBoardTuning ? SkateMotor.Frequency :
            boardBehaviour == BoardBehaviour.Shopify ? SkateboardTuning.ShopifyFrequency : SkateboardTuning.Frequency;
        public float ToWorldDistance(float source) => source * Scale;
        public float ToWorldSpeed(float sourcePerStep) => sourcePerStep * Scale * TickRate;
    }
}
