using System;
using UnityEngine;
using UnityEngine.InputSystem;

[Serializable]
public class Crew
{
    public Transform body;
    public Key nextKey;
    public Key manKey;

    [NonSerialized] public int index;
    [NonSerialized] public int selected;
    [NonSerialized] public int slot = -1;
    [NonSerialized] public bool manning;
}

public class Ship : MonoBehaviour
{
    [SerializeField] Station[] stations;   // order = Next cycle order
    [SerializeField] Crew[] crew;          // 2 players

    [Header("Movement")]
    [SerializeField] float forwardSpeed = 2f;
    [SerializeField] float levelHalfWidth = 8f;

    [Header("Steering")]
    // Sideways speed for 0, 1 or 2+ net crew pulling. Sails and hooks count equally.
    [SerializeField] float[] turnSpeeds = { 0f, 2f, 5f };

    [Header("Tilt")]
    [SerializeField] Transform visual;     // child holding the model and stations
    [SerializeField] float maxRoll = 20f;  // lean sideways
    [SerializeField] float maxYaw = 15f;   // nose turns
    [SerializeField] float tiltSmoothTime = 0.25f;
    
    [SerializeField] float speedChange = 2f;   // sails add, hooks subtract
    [SerializeField] float maxPitch = 10f;     // lean forward/back

    [Header("Feel")]
    [SerializeField] float walkSpeed = 10f;

    public event Action<Crew, Station> SelectionChanged;
    public event Action<Station> OccupancyChanged;
    public event Action<Crew, Station> ManFailed;

    Vector3 tilt, tiltVelocity;                // x = roll, y = pitch, z = yaw

    void Start()
    {
        if (visual == null) visual = transform;

        for (int i = 0; i < crew.Length; i++)
        {
            crew[i].index = i;
            Select(crew[i], (i + 1) % stations.Length);
        }
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null)
        {
            foreach (var c in crew)
            {
                if (kb[c.nextKey].wasPressedThisFrame) Next(c);
                if (kb[c.manKey].wasPressedThisFrame) ToggleMan(c);
            }
        }

        Vector2 pull = CrewPull(out float yawTorque);
        MoveShip(pull);
        TiltShip(pull, yawTorque);
        MoveCrew();
    }
    
    Vector2 CrewPull(out float yawTorque)
    {
        Vector2 total = Vector2.zero;
        yawTorque = 0f;

        foreach (var s in stations)
        {
            Vector2 p = s.Pull * s.Count;
            total += p;
            yawTorque += p.x * p.y; // front pulled right = +, rear pulled right = -
        }
        return total;
    }

    void MoveShip(Vector2 pull)
    {
        int steps = Mathf.Min(Mathf.RoundToInt(Mathf.Abs(pull.x)), turnSpeeds.Length - 1);
        float sideSpeed = turnSpeeds[steps] * Mathf.Sign(pull.x);
        float fwd = Mathf.Max(0f, forwardSpeed + pull.y * speedChange);

        var pos = transform.position;
        pos.x = Mathf.Clamp(pos.x + sideSpeed * Time.deltaTime, -levelHalfWidth, levelHalfWidth);
        pos.z += fwd * Time.deltaTime;
        transform.position = pos;
    }

    void TiltShip(Vector2 pull, float yawTorque)
    {
        float max = turnSpeeds.Length - 1;
        Vector2 lean = new Vector2(Mathf.Clamp(pull.x / max, -1f, 1f),
            Mathf.Clamp(pull.y / max, -1f, 1f));
        float yaw = Mathf.Clamp(yawTorque / max, -1f, 1f);

        // Don't lean into the wall
        float x = transform.position.x;
        if ((x >= levelHalfWidth && lean.x > 0) || (x <= -levelHalfWidth && lean.x < 0))
            lean.x = 0f;

        Vector3 target = new Vector3(-lean.x * maxRoll, lean.y * maxPitch, yaw * maxYaw);
        tilt = Vector3.SmoothDamp(tilt, target, ref tiltVelocity, tiltSmoothTime);

        // tilt.x = roll, tilt.y = pitch, tilt.z = yaw
        visual.localRotation = Quaternion.Euler(tilt.y, tilt.z, tilt.x);
    }

    // Positive = right. Port sail/hook pull left, starboard sail/hook pull right.
    int NetPull()
    {
        int net = 0;
        foreach (var s in stations)
        {
            switch (s.Type)
            {
                case StationType.PortSail:
                case StationType.PortHook:
                    net -= s.Count; break;
                case StationType.StarboardSail:
                case StationType.StarboardHook:
                    net += s.Count; break;
            }
        }
        return net;
    }

    void MoveShip(float net)
    {
        float sideSpeed = turnSpeeds[Mathf.Min(Mathf.RoundToInt(Mathf.Abs(net)), turnSpeeds.Length - 1)]
                          * Mathf.Sign(net);

        var pos = transform.position;
        pos.x = Mathf.Clamp(pos.x + sideSpeed * Time.deltaTime, -levelHalfWidth, levelHalfWidth);
        pos.z += forwardSpeed * Time.deltaTime; // always along world Z, so tilting can't steer by accident
        transform.position = pos;
    }
    
    void Next(Crew c)
    {
        if (c.manning) Unman(c);
        Select(c, (c.selected + 1) % stations.Length);
    }

    void Select(Crew c, int index)
    {
        c.selected = index;
        SelectionChanged?.Invoke(c, stations[index]);
    }

    void ToggleMan(Crew c)
    {
        if (c.manning) { Unman(c); return; }

        var station = stations[c.selected];
        if (station.TryJoin(c))
        {
            c.manning = true;
            OccupancyChanged?.Invoke(station);
        }
        else
        {
            ManFailed?.Invoke(c, station);
        }
    }

    void Unman(Crew c)
    {
        var station = stations[c.selected];
        station.Leave(c);
        c.manning = false;
        OccupancyChanged?.Invoke(station);
    }

    void MoveCrew()
    {
        foreach (var c in crew)
        {
            var station = stations[c.selected];
            Vector3 target = c.manning ? station.SlotPosition(c) : station.StandPosition(c);
            c.body.position = Vector3.Lerp(c.body.position, target, walkSpeed * Time.deltaTime);
        }
    }
}