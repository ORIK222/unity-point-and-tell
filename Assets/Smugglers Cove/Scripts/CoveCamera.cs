using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SmugglersCove
{
    /// Drag to look around, scroll to come closer, click to use what is under the pointer.
    public sealed class CoveCamera : MonoBehaviour
    {
        [SerializeField] Vector3 target = new Vector3(0,2.2f,0);
        [SerializeField] float yaw, pitch = 9, distance = 9;
        [SerializeField] Vector2 yawLimits = new Vector2(-55,55), pitchLimits = new Vector2(3,38), distanceLimits = new Vector2(4,14);
        [SerializeField] float degreesPerScreen = 120, smoothing = 9;
        [SerializeField] RectTransform hint;
        [SerializeField] Text hintText;

        Camera view;
        Vector2 pressedAt;
        bool dragging, pressed;
        float nowYaw, nowPitch, nowDistance;

        void Awake()
        {
            view = GetComponent<Camera>();
            (nowYaw,nowPitch,nowDistance) = (yaw,pitch,distance);
        }

        void OnValidate() => Place(yaw,pitch,distance);

        void Update()
        {
            var mouse = Mouse.current;
            if (mouse != null) Use(mouse);
            float k = 1-Mathf.Exp(-smoothing*Time.unscaledDeltaTime);
            nowYaw = Mathf.Lerp(nowYaw,yaw,k);
            nowPitch = Mathf.Lerp(nowPitch,pitch,k);
            nowDistance = Mathf.Lerp(nowDistance,distance,k);
            // A slow drift keeps the picture alive while nobody touches it.
            Place(nowYaw+Mathf.Sin(Time.time*.13f)*1.5f,nowPitch+Mathf.Sin(Time.time*.17f)*.5f,nowDistance);
        }

        void Use(Mouse mouse)
        {
            Vector2 at = mouse.position.ReadValue();
            bool inside = at.x >= 0 && at.y >= 0 && at.x < Screen.width && at.y < Screen.height;
            if (mouse.leftButton.wasPressedThisFrame && inside)
            {
                pressed = true;
                dragging = false;
                pressedAt = at;
            }
            if (pressed && !dragging && Vector2.Distance(at,pressedAt) > Screen.height*.012f) dragging = true;
            if (pressed && dragging)
            {
                var move = mouse.delta.ReadValue()/Screen.height*degreesPerScreen;
                yaw = Mathf.Clamp(yaw+move.x,yawLimits.x,yawLimits.y);
                pitch = Mathf.Clamp(pitch-move.y,pitchLimits.x,pitchLimits.y);
            }
            float scroll = inside ? mouse.scroll.ReadValue().y : 0;
            if (scroll != 0) distance = Mathf.Clamp(distance*Mathf.Pow(.92f,Mathf.Clamp(scroll,-3,3)),distanceLimits.x,distanceLimits.y);

            var under = inside && !dragging && Physics.Raycast(view.ScreenPointToRay(at),out var hit,80) ? hit.collider.GetComponentInParent<Clickable>() : null;
            if (mouse.leftButton.wasReleasedThisFrame && pressed)
            {
                if (!dragging && under) under.Click();
                pressed = dragging = false;
            }
            string words = under ? under.Hint : "";
            hint.gameObject.SetActive(words.Length > 0);
            hintText.text = words;
            hint.position = at+new Vector2(18,-14)*hint.lossyScale.x;
        }

        void Place(float y, float p, float d)
        {
            var turn = Quaternion.Euler(p,y,0);
            transform.SetPositionAndRotation(target-turn*Vector3.forward*d,turn);
        }
    }
}
