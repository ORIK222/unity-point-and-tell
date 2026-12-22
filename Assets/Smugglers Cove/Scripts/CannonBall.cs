using UnityEngine;

namespace SmugglersCove
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CannonBall : MonoBehaviour
    {
        [SerializeField] ParticleSystem splash;

        public void Launch(Vector3 velocity) => GetComponent<Rigidbody>().linearVelocity = velocity;

        void Update()
        {
            if (transform.position.y > 0) return;
            var at = transform.position;
            at.y = 0;
            Instantiate(splash,at,splash.transform.rotation);
            Destroy(gameObject);
        }

        void OnCollisionEnter(Collision hit)
        {
            var barrel = hit.collider.GetComponentInParent<PowderBarrel>();
            if (!barrel) return;
            barrel.Explode();
            Destroy(gameObject);
        }
    }
}
