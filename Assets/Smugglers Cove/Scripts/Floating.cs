using UnityEngine;

namespace SmugglersCove
{
    /// Rides the swell: up and down, and leaning from side to side.
    public sealed class Floating : MonoBehaviour
    {
        [SerializeField] float lift = .1f, roll = 2, pitch = 1, seconds = 6;

        Vector3 place;
        Quaternion turn;
        float phase;

        void Awake()
        {
            transform.GetLocalPositionAndRotation(out place,out turn);
            phase = place.x*.7f+place.z;
        }

        void Update()
        {
            float t = Time.time*Mathf.PI*2/seconds+phase;
            transform.SetLocalPositionAndRotation(place+Vector3.up*Mathf.Sin(t)*lift,
                turn*Quaternion.Euler(Mathf.Sin(t*.83f+1)*pitch,0,Mathf.Sin(t*.71f)*roll));
        }
    }
}
