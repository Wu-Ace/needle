using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// One mesh particle represents a loose handful of straw. Each flight keeps
// its harvest point in world space while its destination follows the intake.
[RequireComponent(typeof(ParticleSystem))]
public sealed class RecoveryDroneSuction : MonoBehaviour
{
    const int MaxBatch = 210;
    const int Capacity = MaxBatch * 4;
    const float BatchSeconds = .5f;
    const float RoverVisualScale = 5f;
    internal bool RearIntake { get; set; }

    readonly HayVisualBudget.Flights visualFlights = new();
    int sequence;
    struct Flight
    {
        public int Generation;
        public Vector3 Source;
        public float Start, Duration, Angle, Radius, Size, Tilt;
        public Color32 Color;
    }

    readonly Flight[] flights = new Flight[Capacity];
    readonly ParticleSystem.Particle[] particles = new ParticleSystem.Particle[Capacity];
    readonly System.Random random = new System.Random();
    int nextSlot;
    ParticleSystem system;
    Mesh straw;
    Material material;

    void Awake()
    {
        system = GetComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Capacity;
        main.startRotation3D = true;
        var emission = system.emission;
        emission.enabled = false;

        straw = BuildHandful();
        material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ??
                                Shader.Find("Sprites/Default"));
        var renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = straw;
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.alignment = ParticleSystemRenderSpace.World;
        // Flight and lifetime are evaluated from the same clock as harvesting.
        system.Play();
        system.Pause();
    }

    float Sample() => (float)random.NextDouble();

    public void Pull(Vector3 surface, int collected)
    {
        int count = Mathf.Min(MaxBatch, collected * 2);
        for (int i = 0; i < count; i++)
        {
            flights[nextSlot] = new Flight
            {
                Generation = ++sequence, Source = surface,
                Start = Time.time + BatchSeconds * i / count,
                Duration = .85f + .38f * Sample(),
                Angle = 2 * Mathf.PI * Sample(),
                Radius = 2.25f * Mathf.Sqrt(Sample()),
                Size = (.52f + .65f * Sample()) * (RearIntake ? RoverVisualScale : 1f),
                Tilt = Sample() * 360,
                Color = Color.Lerp(new Color(.66f, .40f, .12f), new Color(1, .87f, .51f), Sample())
            };
            nextSlot = (nextSlot + 1) % Capacity;
        }
    }

    void LateUpdate()
    {
        visualFlights.Begin(this);
        int live = 0;
        Vector3 intake = transform.position;
        float now = Time.time;
        for (int i = 0; i < flights.Length; i++)
        {
            ref Flight flight = ref flights[i];
            float age = now - flight.Start;
            if (age < 0 || age >= flight.Duration) continue;
            if (!visualFlights.Show(i, flight.Generation)) continue;
            float t = age / flight.Duration;
            float angle = flight.Angle + t * (2.8f + t);
            ref ParticleSystem.Particle p = ref particles[live++];
            p.randomSeed = (uint)i + 1;
            if (RearIntake)
            {
                float remaining = 1f - t * (.6f + .4f*t);
                float radius = flight.Radius * RoverVisualScale;
                // The fan follows the rear bumper even while reversing or steering.
                Vector3 offset = new Vector3(Mathf.Cos(angle)*radius,
                    -.25f + .55f*Mathf.Sin(t*Mathf.PI),
                    -(1f + radius*(.65f + .35f*Mathf.Sin(angle))));
                p.position = transform.TransformPoint(offset * remaining);
            }
            else p.position = FlightPosition(flight.Source, intake, t, flight.Angle, flight.Radius);
            p.startSize = flight.Size * Mathf.Clamp01((1 - t) * 7);
            p.rotation3D = new Vector3(flight.Tilt + t * 180, angle * Mathf.Rad2Deg, flight.Tilt - t * 240);
            p.startColor = flight.Color;
            p.startLifetime = flight.Duration;
            p.remainingLifetime = flight.Duration - age;
        }
        visualFlights.End();
        system.SetParticles(particles, live);
    }

    // Shared by the rain: run the same suction curve backward to pour loose handfuls.
    public static Vector3 FlightPosition(Vector3 source, Vector3 intake, float t, float angle, float radius)
    {
        float pull=t*(.6f+.4f*t);
        float turn=angle+t*(2.8f+t);
        return Vector3.LerpUnclamped(source,intake,pull)+new Vector3(Mathf.Cos(turn),0,Mathf.Sin(turn))*radius*(1-pull);
    }

    internal static Mesh BuildScatteredBundle(int tuftCount = 3)
    {
        var tuft = BuildHandful();
        var parts = new CombineInstance[tuftCount];
        for (int i = 0; i < parts.Length; i++)
        {
            var rotation = Quaternion.Euler(i * 17f, 360f * i / tuftCount, i * 11f);
            var offset = rotation * Vector3.right * .48f + Vector3.up * ((i - (tuftCount - 1) * .5f) * .22f);
            parts[i] = new CombineInstance { mesh = tuft, transform = Matrix4x4.TRS(offset, rotation, Vector3.one) };
        }
        var bundle = new Mesh { name = "Scattered straw bundle" };
        bundle.CombineMeshes(parts);
        Destroy(tuft);
        return bundle;
    }
    public static Mesh BuildHandful(bool includeBackFaces = true)
    {
        var vertices = new List<Vector3>();
        var indices = new List<int>();
        // Five narrow, bent blades fan out from each tuft. Cross their ribbon
        // planes so tumbling through an edge-on angle still leaves a silhouette.
        for (int i = 0; i < 5; i++)
        {
            float angle = i * 2.4f;
            Vector3 outward = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            Vector3 side = Vector3.Cross(Vector3.up, outward);
            Vector3 root = outward * .035f - Vector3.up * .32f;
            Vector3 bend = outward * .11f + Vector3.up * .08f;
            Vector3 tip = outward * (.20f + .043f * i) + Vector3.up * (.46f - .045f * i);
            int first = vertices.Count;
            vertices.Add(root - side * .022f);
            vertices.Add(root + side * .022f);
            vertices.Add(bend - side * .031f);
            vertices.Add(bend + side * .031f);
            vertices.Add(tip);
            foreach (int index in new[] { 0, 2, 1, 1, 2, 3, 2, 4, 3 })
                indices.Add(first + index);
            if (includeBackFaces)
                foreach (int index in new[] { 1, 2, 0, 3, 2, 1, 3, 4, 2 })
                    indices.Add(first + index);
        }
        var mesh = new Mesh { name = "Loose golden straw" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        return mesh;
    }

    void OnDestroy()
    {
        if (straw) Destroy(straw);
        if (material) Destroy(material);
    }
}
