using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

// La main reste fixée sur l'image (elle ne suit plus la caméra) :
// on peut tourner autour avec le téléphone et la voir sous tous les angles.
// Un doigt = déplacer, deux doigts = tourner / rapprocher-éloigner.
public class HandMover : MonoBehaviour
{
    public List<RectTransform> blockers = new List<RectTransform>();

    Camera cam;
    Vector3 home;
    Quaternion homeRot;
    bool dragging, pinching, faced;
    Vector3 grab;
    float prevDist, prevAngle;

    void Awake()
    {
        home = transform.localPosition;
        homeRot = transform.localRotation;
    }

    void OnEnable() { EnhancedTouchSupport.Enable(); }
    void OnDisable() { EnhancedTouchSupport.Disable(); }

    Vector3 Up { get { return transform.parent != null ? transform.parent.up : Vector3.up; } }

    // Oriente la main vers celui qui regarde, une seule fois, puis elle ne bouge plus.
    public void FaceCamera()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;
        Vector3 to = Vector3.ProjectOnPlane(cam.transform.position - transform.position, Up);
        if (to.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(-to.normalized, Up);
    }

    public void Recenter()
    {
        transform.localPosition = home;
        transform.localRotation = homeRot;
        FaceCamera();
    }

    bool OverUI(Vector2 p)
    {
        for (int i = 0; i < blockers.Count; i++)
        {
            var r = blockers[i];
            if (r != null && r.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(r, p, null)) return true;
        }
        return false;
    }

    Vector3 ToWorld(Vector2 screen, float depth)
    {
        return cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, depth));
    }

    void Update()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;
        if (!faced) { FaceCamera(); faced = true; }

        var touches = Touch.activeTouches;
        if (touches.Count >= 2) { Two(touches[0].screenPosition, touches[1].screenPosition); return; }
        pinching = false;

        if (touches.Count == 1) { One(touches[0].screenPosition, touches[0].phase == UnityEngine.InputSystem.TouchPhase.Began); return; }

        var mouse = Mouse.current;                       // confort dans l'éditeur
        if (mouse != null && mouse.leftButton.isPressed)
        {
            One(mouse.position.ReadValue(), mouse.leftButton.wasPressedThisFrame);
            return;
        }
        dragging = false;
    }

    void One(Vector2 pos, bool began)
    {
        float depth = cam.WorldToScreenPoint(transform.position).z;
        if (began)
        {
            dragging = !OverUI(pos);
            if (dragging) grab = transform.position - ToWorld(pos, depth);
            return;
        }
        if (!dragging) return;
        transform.position = ToWorld(pos, depth) + grab;
    }

    void Two(Vector2 a, Vector2 b)
    {
        float dist = Vector2.Distance(a, b);
        float angle = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
        if (!pinching || OverUI((a + b) * 0.5f))
        {
            pinching = true; prevDist = dist; prevAngle = angle; dragging = false;
            return;
        }
        if (prevDist > 1f)
        {
            float k = Mathf.Clamp(dist / prevDist, 0.5f, 2f);
            var sp = cam.WorldToScreenPoint(transform.position);
            sp.z = Mathf.Clamp(sp.z / k, 0.12f, 4f);
            transform.position = cam.ScreenToWorldPoint(sp);
        }
        transform.RotateAround(transform.position, Up, -Mathf.DeltaAngle(prevAngle, angle));
        prevDist = dist; prevAngle = angle;
    }
}
