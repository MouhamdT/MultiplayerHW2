using Fusion;
using UnityEngine;

//missile that flies forward, destroys enemy drones and damages enemy ships
public class Projectile : NetworkBehaviour
{
    [SerializeField] private float speed = 10f;
    [SerializeField] private float lifetime = 2f;
    [SerializeField] private float hitRadius = 0.6f;
    [SerializeField] private float despawnDelay = 0.3f;
    [SerializeField] private SpriteRenderer visual;
    //5 missiles that match the 5 ship colors
    [SerializeField] private Sprite[] missileSprites;
    //normal prefab and not a network one, everyone creates his own
    [SerializeField] private ParticleSystem hitEffectPrefab;

    [Networked] private TickTimer LifeTimer { get; set; }

    //character index of the shooter
    [Networked, OnChangedRender(nameof(ColorChanged))]
    public int ColorIndex { get; set; }

    //tells everyone it hit a ship in case their own physics missed it
    [Networked, OnChangedRender(nameof(ShowHit))]
    private NetworkBool HasHit { get; set; }

    private bool isHitShown;

    public override void Spawned()
    {
        ColorChanged();

        if (HasStateAuthority)
        {
            LifeTimer = TickTimer.CreateFromSeconds(Runner, lifetime);
        }
    }

    //ships 1-5 and 6-10 share the 5 colors
    private void ColorChanged()
    {
        visual.sprite = missileSprites[ColorIndex % missileSprites.Length];
    }

    //runs on every computer because each one has its own physics
    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerCharacter ship = PlayerCharacter.FindByCollider(other);

        //our own missile never hits us
        if (isHitShown || ship == null || ship.Owner == Object.StateAuthority)
        {
            return;
        }

        ShowHit();

        //only the shooter sends the hit so it counts once
        if (HasStateAuthority)
        {
            HasHit = true;
            ship.RequestHit(transform.position);
            //wait a bit before the despawn so the others also see the hit
            LifeTimer = TickTimer.CreateFromSeconds(Runner, despawnDelay);
        }
    }

    //local effect that shows only once
    private void ShowHit()
    {
        if (isHitShown)
        {
            return;
        }

        isHitShown = true;
        visual.enabled = false;
        Instantiate(hitEffectPrefab, transform.position, Quaternion.identity);
    }

    public override void FixedUpdateNetwork()
    {
        //only the shooter moves it
        if (!HasStateAuthority)
        {
            return;
        }

        transform.position += transform.up * speed * Runner.DeltaTime;

        if (!HasHit && HitDrone())
        {
            Runner.Despawn(Object);
            return;
        }

        if (LifeTimer.Expired(Runner))
        {
            Runner.Despawn(Object);
        }
    }

    private bool HitDrone()
    {
        foreach (Block block in Block.All)
        {
            //our own drones are cover so we fly through them
            if (block.Owner == Object.StateAuthority)
            {
                continue;
            }

            if (Vector2.Distance(block.transform.position, transform.position) < hitRadius)
            {
                block.RequestDestroy();
                return true;
            }
        }
        return false;
    }
}
