using UnityEngine;

[DefaultExecutionOrder(80)]
public sealed class MatchStatisticsRecorder : MonoBehaviour
{
    public struct Flight
    {
        public float Speed, TopSpeed, Distance;

        internal void Sample(Vector3 delta, float dt)
        {
            Distance += delta.magnitude;
            Speed = dt > 0f ? delta.magnitude / dt : 0f;
            TopSpeed = Mathf.Max(TopSpeed, Speed);
        }
    }

    public Flight Bird { get; private set; }
    public Flight Pilot { get; private set; }
    public float Elapsed => session ? FarmFlightSession.RoundDurationSeconds - session.RemainingSeconds : 0f;

    private FarmFlightSession session;
    private Transform bird, aircraft;
    private Vector3 lastBird, lastAircraft;
    private bool sampled;
    private int revision;

    public void Bind(FarmFlightSession round, Transform birdRoot, Transform aircraftRoot)
    {
        session = round;
        bird = birdRoot;
        aircraft = aircraftRoot;
    }

    private void LateUpdate()
    {
        if (!session || !bird || !aircraft) return;
        if (session.State == FarmFlightSession.Phase.Waiting)
        {
            Bird = Pilot = default;
            sampled = false;
            return;
        }

        if (session.State != FarmFlightSession.Phase.Flying)
        {
            sampled = false;
            return;
        }

        if (sampled && revision == session.SpawnRevision && Time.deltaTime > 0f)
        {
            var birdFlight = Bird;
            var pilotFlight = Pilot;
            birdFlight.Sample(bird.position - lastBird, Time.deltaTime);
            pilotFlight.Sample(aircraft.position - lastAircraft, Time.deltaTime);
            Bird = birdFlight;
            Pilot = pilotFlight;
        }

        sampled = true;
        revision = session.SpawnRevision;
        lastBird = bird.position;
        lastAircraft = aircraft.position;
    }
}
