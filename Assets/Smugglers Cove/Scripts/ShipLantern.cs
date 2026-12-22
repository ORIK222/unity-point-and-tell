using UnityEngine;

namespace SmugglersCove
{
    public sealed class ShipLantern : Clickable
    {
        [SerializeField, Tooltip("How nervous the flame is")] float flickerSpeed = 26;
        [SerializeField, Range(0,1)] float flickerDepth = .75f;
        [SerializeField] Light lamp;
        [SerializeField] Renderer flame;

        static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock look;
        Color color;
        float brightness, offset;
        bool lit = true;

        public override string Hint => lit ? "Put out the lantern" : "Light the lantern";

        void Awake()
        {
            look = new MaterialPropertyBlock();
            brightness = lamp.intensity;
            color = flame.sharedMaterial.GetColor(Emission);
            offset = Random.value*100;
        }

        public override void Click() => lit = !lit;

        void Update()
        {
            float now = lit ? 1-flickerDepth*Mathf.PerlinNoise(Time.time*flickerSpeed,offset) : 0;
            lamp.intensity = brightness*now;
            look.SetColor(Emission,color*now);
            flame.SetPropertyBlock(look);
        }
    }
}
