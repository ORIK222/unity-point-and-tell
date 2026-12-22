using UnityEngine;

namespace SmugglersCove
{
    public sealed class TreasureChest : Clickable
    {
        [SerializeField] float openAngle = 105;
        [SerializeField, Tooltip("Time from shut to open")] float openSeconds = 9;
        [SerializeField] Transform lid;
        [SerializeField] Light glow;
        [SerializeField] ParticleSystem sparkle;

        bool open;
        float amount, brightness;

        public override string Hint => open ? "Close the chest" : "Open the chest";

        void Awake()
        {
            brightness = glow.intensity;
            glow.intensity = 0;
        }

        public override void Click()
        {
            open = !open;
            if (open) sparkle.Play();
            else sparkle.Stop();
        }

        void Update()
        {
            amount = Mathf.MoveTowards(amount,open ? 1 : 0,Time.deltaTime/openSeconds);
            float eased = Mathf.SmoothStep(0,1,amount);
            lid.localRotation = Quaternion.Euler(-openAngle*eased,0,0);
            glow.intensity = brightness*eased;
        }
    }
}
