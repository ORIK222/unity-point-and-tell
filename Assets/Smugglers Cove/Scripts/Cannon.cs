using System.Collections;
using UnityEngine;

namespace SmugglersCove
{
    /// Fires at the powder barrels that float in the bay.
    public sealed class Cannon : Clickable
    {
        [SerializeField, Tooltip("Metres per second. The floating barrels are 15 metres away")] float muzzleSpeed = 9;
        [SerializeField] float reloadSeconds = 1.6f;
        [SerializeField, Tooltip("How far the gun rolls back, in metres")] float recoil = .45f;
        [SerializeField] Transform muzzle;
        [SerializeField] Transform carriage;
        [SerializeField] CannonBall ball;
        [SerializeField] ParticleSystem smoke;
        [SerializeField] Light flash;

        float readyAt;

        public override string Hint => Time.time < readyAt ? "Reloading" : "Fire the cannon";

        public override void Click()
        {
            if (Time.time < readyAt) return;
            readyAt = Time.time+reloadSeconds;
            var shot = Instantiate(ball,muzzle.position,muzzle.rotation);
            shot.Launch(muzzle.forward*muzzleSpeed);
            smoke.Play(true);
            StopAllCoroutines();
            StartCoroutine(Kick());
        }

        IEnumerator Kick()
        {
            for (float t = 0; t < reloadSeconds; t += Time.deltaTime)
            {
                float back = t < .08f ? t/.08f : 1-Mathf.SmoothStep(0,1,(t-.08f)/(reloadSeconds-.08f));
                carriage.localPosition = Vector3.back*recoil*back;
                flash.intensity = Mathf.Max(0,1-t/.12f)*60;
                yield return null;
            }
            carriage.localPosition = Vector3.zero;
            flash.intensity = 0;
        }
    }
}
