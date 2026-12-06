using UnityEngine;

public enum StationType { BowCannon, PortSail, StarboardSail, PortHook, StarboardHook, Repair }

public class Station : MonoBehaviour
{
    [SerializeField] StationType type;
    [SerializeField] Transform standPoint;  // where selected-but-not-manning players wait
    [SerializeField] Transform[] slots;     // one per pip, so capacity = slots.Length

    Crew[] occupants;

    public StationType Type => type;
    public int Capacity => slots.Length;
    public int Count { get; private set; }
    public bool IsFull => Count >= Capacity;

    void Awake() => occupants = new Crew[slots.Length];
    
    public Vector2 Pull
    {
        get
        {
            switch (type)
            {
                case StationType.StarboardSail:  return new Vector2( 1,  1);
                case StationType.PortSail:       return new Vector2(-1,  1);
                case StationType.StarboardHook:  return new Vector2( 1, -1);
                case StationType.PortHook:       return new Vector2(-1, -1);
                default:                         return Vector2.zero;
            }
        }
    }

    public bool TryJoin(Crew crew)
    {
        for (int i = 0; i < occupants.Length; i++)
        {
            if (occupants[i] != null) continue;
            occupants[i] = crew;
            crew.slot = i;
            Count++;
            return true;
        }
        return false;
    }

    public void Leave(Crew crew)
    {
        if (crew.slot < 0 || occupants[crew.slot] != crew) return;
        occupants[crew.slot] = null;
        crew.slot = -1;
        Count--;
    }

    public Vector3 SlotPosition(Crew crew) => slots[crew.slot].position;

    // Small offset so two players selecting the same station don't overlap
    public Vector3 StandPosition(Crew crew) =>
        standPoint.position + Vector3.right * 0.4f * (crew.index - 0.5f);
}