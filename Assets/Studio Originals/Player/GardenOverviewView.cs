using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

/// <summary>Shows the garden from above and lets the player switch to walking.</summary>
public sealed class GardenOverviewView : MonoBehaviour
{
    public Camera overviewCamera;
    public Camera playerCamera;
    public HarvestFirstPersonController playerController;
    private bool exploring;
    private Vector3 overviewPosition;
    private Quaternion overviewRotation;
    private float overviewFov, overviewNearClip;
    private readonly List<GardenBugMotion> targets = new List<GardenBugMotion>();
    private int targetIndex = -1;

    private void Awake()
    {
        if (overviewCamera == null) overviewCamera = GetComponent<Camera>();
        if (playerController == null)
            playerController = FindFirstObjectByType<HarvestFirstPersonController>(FindObjectsInactive.Include);
        if (playerCamera == null && playerController != null)
            playerCamera = playerController.GetComponentInChildren<Camera>(true);
        if (overviewCamera != null)
        {
            overviewPosition = overviewCamera.transform.position;
            overviewRotation = overviewCamera.transform.rotation;
            overviewFov = overviewCamera.fieldOfView;
            overviewNearClip = overviewCamera.nearClipPlane;
        }
        SetExploring(false);
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (keyboard.fKey.wasPressedThisFrame)
        {
            RestoreOverview();
            SetExploring(!exploring);
        }
        if (keyboard.bKey.wasPressedThisFrame) CycleTarget();
    }

    private void CycleTarget()
    {
        if (targets.Count == 0)
        {
            var all = new List<GardenBugMotion>();
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                var bug = root.GetComponent<GardenBugMotion>();
                if (bug != null) all.Add(bug);
            }
            all.Sort((a, b) => Order(a.kind).CompareTo(Order(b.kind)));
            foreach (var bug in all)
                if (!targets.Exists(t => t.kind == bug.kind)) targets.Add(bug);
        }
        targetIndex++;
        if (targetIndex >= targets.Count) RestoreOverview();
        else
        {
            SetExploring(false);
            FrameTarget(true);
        }
    }

    private static int Order(GardenBugMotion.BugKind kind)
    {
        switch (kind)
        {
            case GardenBugMotion.BugKind.Butterfly: return 0;
            case GardenBugMotion.BugKind.Ladybug: return 1;
            case GardenBugMotion.BugKind.Ant: return 2;
            case GardenBugMotion.BugKind.Spider: return 3;
            default: return 4;
        }
    }

    private void LateUpdate()
    {
        if (!exploring && targetIndex >= 0) FrameTarget(false);
    }

    private void FrameTarget(bool snap)
    {
        if (overviewCamera == null || targetIndex < 0 || targetIndex >= targets.Count) return;
        var target = targets[targetIndex];
        if (target == null) return;
        var rs = target.GetComponentsInChildren<Renderer>(true);
        Bounds bounds = new Bounds(target.transform.position, Vector3.one * 0.1f);
        bool found = false;
        foreach (var r in rs)
        {
            if (!r.enabled) continue;
            if (!found) { bounds = r.bounds; found = true; }
            else bounds.Encapsulate(r.bounds);
        }
        float size = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
        float distance = Mathf.Clamp(size * 2.2f, 0.65f, 3.5f);
        bool ground = target.kind == GardenBugMotion.BugKind.Ant || target.kind == GardenBugMotion.BugKind.Spider ||
                      target.kind == GardenBugMotion.BugKind.Ladybug || target.kind == GardenBugMotion.BugKind.Caterpillar;
        Vector3 offset = ground ? new Vector3(0.65f, 1.4f, -0.8f) : new Vector3(0.8f, 0.55f, -1f);
        Vector3 position = bounds.center + offset.normalized * distance;
        Quaternion rotation = Quaternion.LookRotation(bounds.center - position, Vector3.up);
        float t = snap ? 1f : 1f - Mathf.Exp(-8f * Time.deltaTime);
        overviewCamera.transform.position = Vector3.Lerp(overviewCamera.transform.position, position, t);
        overviewCamera.transform.rotation = Quaternion.Slerp(overviewCamera.transform.rotation, rotation, t);
        overviewCamera.fieldOfView = 45f;
        overviewCamera.nearClipPlane = 0.03f;
    }

    private void RestoreOverview()
    {
        targetIndex = -1;
        if (overviewCamera == null) return;
        overviewCamera.transform.SetPositionAndRotation(overviewPosition, overviewRotation);
        overviewCamera.fieldOfView = overviewFov;
        overviewCamera.nearClipPlane = overviewNearClip;
    }

    private void SetExploring(bool value)
    {
        exploring = value;
        if (playerController != null) playerController.enabled = value;
        if (overviewCamera != null)
        {
            overviewCamera.tag = value ? "Untagged" : "MainCamera";
            overviewCamera.enabled = !value;
        }
        if (playerCamera != null)
        {
            playerCamera.tag = value ? "MainCamera" : "Untagged";
            playerCamera.enabled = value;
        }
    }

    private void OnGUI()
    {
        if (BreedingMenu.IsOpen) return;
        string focus = targetIndex >= 0 && targetIndex < targets.Count && targets[targetIndex] != null
            ? "  |  Watching " + targets[targetIndex].kind : "";
        GUI.Box(new Rect(14f, Screen.height - 48f, 205f, 34f),
            exploring ? "F  |  Garden overview" : "F  |  Walk");
        if (!exploring && GUI.Button(new Rect(225f, Screen.height - 48f, 230f, 34f),
            "B  |  Watch bugs" + focus)) CycleTarget();
    }
}
