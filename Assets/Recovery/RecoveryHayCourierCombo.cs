using System.Collections.Generic;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

internal sealed partial class RecoveryHayCourier
{
    private int copies = 1;
    private long pendingHay;
    private long addedHay;
    private Transform vehicle;
    private HayCourierTruckModel truckModel;
    private float truckWheelDegrees;
    private const float TruckScale = 1.5f;
    private const float TruckStopClearance = 5.35f;
    private readonly List<PhysicsPlayerController> truckCandidates = new List<PhysicsPlayerController>();
    private readonly HashSet<ulong> truckHitClients = new HashSet<ulong>();
    private Transform tippingBed;
    private Transform vehicleCargo;
    private const float CartReleaseStart = 4.91f;
    private const float CartReleaseInterval = .055f;
    private readonly List<Transform> cartBales = new List<Transform>();
    private int releasedCartBales;
    private Vector3 cargoOrigin;
    private Quaternion cargoRotation;
    private bool Truck => copies >= 100;
    private Vector3 CarryPosition => copies >= 10 ? new Vector3(0f, .99f, .91f) : new Vector3(0f, .82f, .42f);

    private void BeginDeposit()
    {
        pendingHay = (long)copies * HayPerDelivery;
        DepositNextLoad();
        RecoveryGiftSound.Play("airdrop-land", transform.position, null, .46f);
    }

    private void DepositNextLoad()
    {
        if (pendingHay == 0) return;
        int request = (int)System.Math.Min(HayPerDelivery, pendingHay);
        pendingHay -= request;
        float radius = Truck ? 3.8f : copies >= 50 ? 2.6f : copies >= 10 ? 1.7f : 1f;
        Vector3 landingPoint = truckModel != null ? Landing + transform.forward * 2.9f : Landing;
        int added = RecoveryYeetCannon.Deposit(pile, GiftSender, () => pile.AddCourierHayServer(landingPoint, request, radius));
        if (GiftSender != null) GiftSender.Added += added;
        if (added > 0) RecoveryHayCountHud.RecordCourierDelivery(pile, added);
        addedHay += added;
        if (pendingHay == 0) Debug.Log($"[HayCourier] Delivered hay: {addedHay}; copies={copies}");
    }

    private void BuildVehicle(float courierHeight)
    {
        vehicle = Child(transform, Truck ? "Loaded hay truck" : "Loaded wheelbarrow", Vector3.zero);
        if (Truck)
        {
            vehicle.localRotation = Quaternion.Euler(0f, 180f, 0f);
            body.localPosition = new Vector3(0f, .88f, -1.15f);
            body.localRotation = vehicle.localRotation;
            foreach (var renderer in body.GetComponentsInChildren<MeshRenderer>())
                if (!renderer.transform.IsChildOf(bundle)) renderer.enabled = false;
            truckModel = HayCourierTruckModel.TryCreate(vehicle);
            vehicle.localScale = Vector3.one * TruckScale;
            if (truckModel != null)
            {
                bundle.gameObject.SetActive(false);
                HeadAnchor.SetParent(vehicle, false);
                HeadAnchor.localPosition = Vector3.up * 3.65f;
                return;
            }
            BuildTruck();
        }
        else
        {
            vehicle.localPosition = Vector3.forward * 1.03f;
            tippingBed = Child(vehicle, "Wheelbarrow tipping pivot", new Vector3(0f, .30f, .48f));
            var cartPrefab = pile.CourierWheelbarrowPrefab;
            if (cartPrefab)
            {
                var cartVisual = Child(tippingBed, "Wheelbarrow model", -tippingBed.localPosition);
                cartVisual.localRotation = Quaternion.Euler(0f, 180f, 0f);
                CopyMeshVisuals(cartPrefab.transform, cartVisual);
                RecoveryFarmTools.Apply(cartVisual.Find("Stylized Wheelbarrow Model"), HayTool.Wheelbarrow);
            }
            else
            {
                Paint(tippingBed, "Cart tray", new Vector3(0f, .31f, -.42f), new Vector3(.95f, .37f, 1.15f), new Color(.27f, .56f, .53f));
                Paint(vehicle, "Cart wheel", new Vector3(0f, .27f, .48f), new Vector3(.55f, .14f, .55f), new Color(.12f, .13f, .12f), true);
            }
        }

        float deckHeight = Truck ? 1.30f : .78f;
        float cargoHeight = Truck ? courierHeight * 2.2f : courierHeight * 3f;
        vehicleCargo = Child(tippingBed, "Stacked hay cargo", new Vector3(0f, deckHeight, Truck ? -.67f : -.05f) - tippingBed.localPosition);
        Vector3 size = bundle.localScale;
        int layers = Truck ? 4 : 6;
        int lanes = Truck ? 2 : 1;
        int rows = Truck ? 3 : 2;
        float layerHeight = cargoHeight / layers;
        var templateRenderers = bundle.GetComponentsInChildren<MeshRenderer>();
        var tint = new MaterialPropertyBlock();
        for (int layer = 0; layer < layers; layer++)
        for (int row = 0; row < rows; row++)
        for (int lane = 0; lane < lanes; lane++)
        {
            var bale = Instantiate(bundle, vehicleCargo, false);
            if (!Truck) cartBales.Add(bale);
            var baleRenderers = bale.GetComponentsInChildren<MeshRenderer>();
            for (int piece = 0; piece < templateRenderers.Length; piece++)
            {
                templateRenderers[piece].GetPropertyBlock(tint);
                baleRenderers[piece].SetPropertyBlock(tint);
            }
            float x = (lane - (lanes - 1) * .5f) * 1.09f + .088f * Mathf.Sin(layer * 2f);
            float z = (row - (rows - 1) * .5f) * (Truck ? .97f : .55f);
            bale.localPosition = new Vector3(x, (layer + .5f) * layerHeight, z);
            bale.localRotation = Quaternion.Euler(0f, (layer % 2 == 0 ? -3f : 3f), 0f);
            bale.localScale = new Vector3(size.x * (Truck ? .88f : .78f), layerHeight / .64f, size.z * (Truck ? 1.15f : .69f));
        }
        bundle.gameObject.SetActive(false);
        HeadAnchor.SetParent(vehicle, false);
        HeadAnchor.localPosition = Vector3.up * (deckHeight + cargoHeight + .17f);
    }

    private void BuildTruck()
    {
        var blue = new Color(.10f, .43f, .49f);
        var metal = new Color(.19f, .22f, .23f);
        var wood = new Color(.48f, .27f, .12f);
        var glass = new Color(.22f, .40f, .52f);
        Paint(vehicle, "Truck chassis", new Vector3(0f, .73f, 0f), new Vector3(2.18f, .32f, 5.65f), metal);
        Paint(vehicle, "Cab", new Vector3(0f, 1.47f, 1.55f), new Vector3(2.22f, 1.65f, 1.56f), blue);
        Paint(vehicle, "Hood", new Vector3(0f, 1.16f, 2.54f), new Vector3(2.12f, .86f, .83f), blue);
        Paint(vehicle, "Windshield", new Vector3(0f, 1.88f, 2.34f), new Vector3(1.82f, .60f, .06f), glass);
        Paint(vehicle, "Front bumper", new Vector3(0f, .65f, 2.98f), new Vector3(2.26f, .22f, .17f), metal);
        foreach (float side in new[] { -1f, 1f })
        {
            Paint(vehicle, "Cab side glass", new Vector3(side * 1.12f, 1.9f, 1.52f), new Vector3(.06f, .58f, .88f), glass);
            Paint(vehicle, "Headlamp", new Vector3(side * .77f, 1.18f, 2.97f), new Vector3(.36f, .30f, .08f), new Color(1f, .88f, .56f));
            Paint(vehicle, "Reversing lamp", new Vector3(side * .79f, .75f, -2.87f), new Vector3(.31f, .17f, .07f), new Color(.97f, .27f, .12f));
            foreach (float axle in new[] { -1.93f, -.91f, 1.86f })
            {
                Paint(vehicle, "Truck tire", new Vector3(side * 1.02f, .50f, axle), new Vector3(1.02f, .24f, 1.02f), metal, true);
                Paint(vehicle, "Wheel hub", new Vector3(side * 1.26f, .50f, axle), new Vector3(.45f, .04f, .45f), glass, true);
            }
        }
        tippingBed = Child(vehicle, "Dump bed hinge", new Vector3(0f, 1.03f, -2.7f));
        Paint(tippingBed, "Flatbed", Vector3.forward * 1.86f, new Vector3(2.43f, .28f, 3.85f), wood);
        foreach (float side in new[] { -1f, 1f })
            Paint(tippingBed, "Sideboard", new Vector3(side * 1.17f, .30f, 1.86f), new Vector3(.13f, .56f, 3.85f), wood);
    }

    private static Transform Child(Transform parent, string name, Vector3 position)
    {
        var child = new GameObject(name).transform;
        child.SetParent(parent, false);
        child.localPosition = position;
        return child;
    }

    private static void CopyMeshVisuals(Transform source, Transform target)
    {
        var mesh = source.GetComponent<MeshFilter>();
        var renderer = source.GetComponent<MeshRenderer>();
        if (mesh && renderer)
        {
            target.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
            target.gameObject.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
        }
        foreach (Transform sourceChild in source)
        {
            if (!sourceChild.gameObject.activeSelf) continue;
            var child = Child(target, sourceChild.name, sourceChild.localPosition);
            child.localRotation = sourceChild.localRotation;
            child.localScale = sourceChild.localScale;
            CopyMeshVisuals(sourceChild, child);
        }
    }

    private void Paint(Transform parent, string name, Vector3 position, Vector3 scale, Color color, bool wheel = false)
    {
        var piece = GameObject.CreatePrimitive(wheel ? PrimitiveType.Cylinder : PrimitiveType.Cube);
        piece.name = name;
        Destroy(piece.GetComponent<Collider>());
        piece.transform.SetParent(parent, false);
        piece.transform.localPosition = position;
        piece.transform.localScale = scale;
        if (wheel) piece.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        var renderer = piece.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = strawMaterial;
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_BaseColor", color);
        renderer.SetPropertyBlock(tint);
    }

    private void CheckTruckImpact(Vector3 lastPosition, Vector3 position)
    {
        if (!pile.IsServer) return;
        Vector3 forward = vehicle.forward;
        float travel = Vector3.Dot(position - lastPosition, forward);
        if (Mathf.Abs(travel) <= .001f) return;
        Vector3 direction = travel > 0f ? forward : -forward;
        float rear = -3.03f * TruckScale + Mathf.Min(travel, 0f) - .34f;
        float front = 3.20f * TruckScale + Mathf.Max(travel, 0f) + .34f;
        Quaternion inverse = Quaternion.Inverse(vehicle.rotation);
        PhysicsPlayerController.CopySpawnedPlayers(truckCandidates);
        foreach (var player in truckCandidates)
        {
            if (!player || player.gameObject.scene != gameObject.scene || player.IsRagdollActive ||
                player.IsExternallyDriven || truckHitClients.Contains(player.OwnerClientId)) continue;

            Vector3 foot = inverse * (player.transform.position - lastPosition);
            if (Mathf.Abs(foot.x) > 1.32f * TruckScale + .34f || foot.z < rear || foot.z > front ||
                foot.y < -1.30f || foot.y > 1.95f * TruckScale) continue;

            var vitals = player.GetComponent<PlayerVitals>();
            Vector3 side = vehicle.right * (foot.x < 0f ? -1f : 1f);
            if (!vitals || !vitals.TryFanPushServer(2.4f, direction * 8f + side * 6f + Vector3.up * 9f)) continue;
            truckHitClients.Add(player.OwnerClientId);
            player.GetComponentInChildren<NativeMolePlayer>(true)?.BeginImpactTumble();
            RecoveryGiftSound.Play("courier-impact", player.transform.position, null, .82f);
            GameplayCameraShake.Impulse(player.transform.position, 6f, .45f, .25f);
        }
    }

    private void UpdateModelTruck()
    {
        const float unloadDuration = 2.7f;
        const float closeDuration = .75f;
        float progress = Mathf.Clamp01((age - RunTime) / unloadDuration);
        float exitStart = RunTime + unloadDuration + closeDuration;
        float route = age <= exitStart ? Mathf.SmoothStep(0f, 1f, age / RunTime) : 1f - (age - exitStart) / RunTime;
        Vector3 position = Vector3.Lerp(start, end, route);
        FollowTerrain(ref position);
        float wheelDistance = Vector3.Dot(position - transform.position, vehicle.forward);
        truckWheelDegrees = Mathf.Repeat(truckWheelDegrees + wheelDistance / (.54f * TruckScale) * Mathf.Rad2Deg, 360f);
        CheckTruckImpact(transform.position, position);
        transform.position = position;

        float frame = Mathf.Lerp(31f, 111f, progress);
        if (progress >= 1f)
            frame = Mathf.Lerp(111f, 31f, Mathf.InverseLerp(exitStart - closeDuration, exitStart, age));
        truckModel.Animate(frame, truckWheelDegrees, progress < 1f);

        // Let the bales clear the open tailgate before growing the pile.
        if (!delivered && progress >= .68f)
        {
            delivered = true;
            GameplayCameraShake.Impulse(transform.position, 6f, .28f, .18f);
            BeginDeposit();
        }
        else if (delivered) DepositNextLoad();

        if (route <= 0f && delivered && pendingHay == 0) Depart();
    }

    private void ReleaseCartBales()
    {
        if (age < CartReleaseStart) return;
        int wanted = Mathf.Min(cartBales.Count, 1 + Mathf.FloorToInt((age - CartReleaseStart) / CartReleaseInterval));
        while (releasedCartBales < wanted)
        {
            int index = cartBales.Count - 1 - releasedCartBales++;
            var bale = cartBales[index];
            bale.SetParent(null, true);
            foreach (var collider in bale.GetComponentsInChildren<Collider>()) collider.enabled = false;
            var box = bale.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(1.14f, .63f, .72f);
            bale.gameObject.layer = 2;
            var body = bale.gameObject.AddComponent<Rigidbody>();
            body.mass = 2f;
            body.linearDamping = .26f;
            body.angularDamping = .23f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            float side = (index % 2 == 0 ? 1f : -1f) * (.35f + .04f * index);
            body.linearVelocity = transform.forward * (1.05f + .05f * index) + transform.right * side;
            body.angularVelocity = transform.right * (1.5f + .09f * index) + transform.forward * side;
        }
    }

    private FarmBroadcastView unloadView;

    private void UpdateVehicle()
    {
        if (unloadView && age >= RunTime)
        {
            unloadView.FrameCourierArrival(transform, true);
            unloadView = null;
        }
        if (truckModel != null)
        {
            UpdateModelTruck();
            return;
        }
        const float unloadEnd = 6.2f;
        float route = age <= unloadEnd ? Mathf.SmoothStep(0f, 1f, age / RunTime) : 1f - (age - unloadEnd) / RunTime;
        Vector3 position = Vector3.Lerp(start, end, route);
        FollowTerrain(ref position);
        if (Truck) CheckTruckImpact(transform.position, position);
        transform.position = position;

        if (!Truck)
        {
            float stride = (age < RunTime || age > unloadEnd) ? Mathf.Sin(age * 18f) * 29f : 0f;
            limbs[1].localRotation = Quaternion.Euler(-56f, 0f, 0f);
            limbs[2].localRotation = limbs[1].localRotation;
            limbs[3].localRotation = Quaternion.Euler(stride, 0f, 0f);
            limbs[4].localRotation = Quaternion.Euler(-stride, 0f, 0f);
        }
        float tilt = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RunTime, DeliveryTime, age));
        tippingBed.localRotation = Quaternion.Euler((Truck ? -52f : 60f) * tilt * (1f - Mathf.InverseLerp(5.6f, unloadEnd, age)), 0f, 0f);
        if (!Truck) ReleaseCartBales();
        if (!delivered && age >= (Truck ? DeliveryTime : 5.57f))
        {
            delivered = true;
            if (Truck)
            {
                cargoOrigin = vehicleCargo.position;
                cargoRotation = vehicleCargo.rotation;
                vehicleCargo.SetParent(transform, true);
                GameplayCameraShake.Impulse(transform.position, 6f, .28f, .18f);
            }
            BeginDeposit();
        }
        else if (delivered) DepositNextLoad();

        if (Truck && delivered && vehicleCargo.gameObject.activeSelf)
        {
            float spill = Mathf.InverseLerp(DeliveryTime, 5.9f, age);
            Vector3 target = Landing;
            target.y = pile.ClearingSurface(target);
            vehicleCargo.position = Vector3.Lerp(cargoOrigin, target, spill * spill) + Vector3.up * (.3f * Mathf.Sin(spill * Mathf.PI));
            vehicleCargo.rotation = cargoRotation * Quaternion.Euler(88f * spill, 0f, 0f);
            if (spill >= 1f) vehicleCargo.gameObject.SetActive(false);
        }
        if (age >= unloadEnd && !Truck)
            transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(start - end, Vector3.up));
        if (route <= 0f && delivered && pendingHay == 0) Depart();
    }
}
