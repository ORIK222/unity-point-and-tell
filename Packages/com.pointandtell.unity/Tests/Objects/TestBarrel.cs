using UnityEngine;

namespace PointAndTell.Tests
{
    [AddComponentMenu("")]
    public sealed class TestBarrel : MonoBehaviour
    {
        [SerializeField] float force = 400;
        [SerializeField] string apiKey = "abc123";
        public Vector3 push = new Vector3(0,2.5f,0);
        int health = 37;

        public void Hurt(int amount) => health -= amount;

        public float Force => force+health*0+apiKey.Length*0;
    }
}
