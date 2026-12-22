using System.Collections;
using UnityEngine;

namespace SmugglersCove
{
    /// Blows apart when clicked or hit, sets off the barrels near it and comes back after a while.
    public sealed class PowderBarrel : Clickable
    {
        [SerializeField, Tooltip("How fast the staves fly, in metres per second")] float blastSpeed = 1.2f;
        [SerializeField, Tooltip("Barrels this close go off too, in metres")] float chainRadius = 1.6f;
        [SerializeField] float returnSeconds = 7;
        [SerializeField] GameObject whole;
        [SerializeField] Rigidbody[] staves;
        [SerializeField] ParticleSystem blast;

        bool gone;

        public override string Hint => gone ? "" : "Light the powder";

        public override void Click() => Explode();

        public void Explode()
        {
            if (gone) return;
            gone = true;
            StartCoroutine(BlowUp());
        }

        IEnumerator BlowUp()
        {
            whole.SetActive(false);
            GetComponent<Collider>().enabled = false;
            blast.Play(true);
            var center = transform.TransformPoint(new Vector3(0,.3f,0));
            var home = new (Vector3 at, Quaternion turn)[staves.Length];
            for (int i = 0; i < staves.Length; i++)
            {
                var stave = staves[i];
                home[i] = (stave.transform.localPosition,stave.transform.localRotation);
                stave.gameObject.SetActive(true);
                var away = (stave.worldCenterOfMass-center).normalized+Vector3.up*.6f+Random.insideUnitSphere*.4f;
                stave.linearVelocity = away*blastSpeed*Random.Range(.7f,1.3f);
                stave.angularVelocity = Random.insideUnitSphere*blastSpeed*2;
            }
            yield return new WaitForSeconds(.12f);
            foreach (var near in Physics.OverlapSphere(center,chainRadius))
                if (near.TryGetComponent<PowderBarrel>(out var other)) other.Explode();
            yield return new WaitForSeconds(returnSeconds);

            for (int i = 0; i < staves.Length; i++)
            {
                staves[i].gameObject.SetActive(false);
                staves[i].transform.SetLocalPositionAndRotation(home[i].at,home[i].turn);
            }
            whole.SetActive(true);
            for (float t = 0; t < 1; t += Time.deltaTime*3)
            {
                whole.transform.localScale = Vector3.one*Mathf.SmoothStep(0,1,t);
                yield return null;
            }
            whole.transform.localScale = Vector3.one;
            GetComponent<Collider>().enabled = true;
            gone = false;
        }
    }
}
