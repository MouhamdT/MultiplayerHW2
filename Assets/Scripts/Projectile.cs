using Fusion;
using UnityEngine;

//flies forward, destroys the first enemy block it hits, and despawns itself after a while
public class Projectile : NetworkBehaviour
{
    [SerializeField] private float speed = 10f;
    [SerializeField] private float lifetime = 2f;
    [SerializeField] private float hitRadius = 0.6f;

    [Networked] private TickTimer LifeTimer { get; set; }

    public override void Spawned()
    {
        if (HasStateAuthority)
        {
            LifeTimer = TickTimer.CreateFromSeconds(Runner, lifetime);
        }
    }

    public override void FixedUpdateNetwork()
    {
        //only the one who shot it moves it, the NetworkTransform shows it to everyone else
        if (!HasStateAuthority)
        {
            return;
        }

        transform.position += transform.up * speed * Runner.DeltaTime;

        foreach (Block block in Block.All)
        {
            //our own blocks are cover, the projectile flies through them
            if (block.Owner == Object.StateAuthority)
            {
                continue;
            }

            if (Vector2.Distance(block.transform.position, transform.position) < hitRadius)
            {
                block.RequestDestroy();
                Runner.Despawn(Object);
                return;
            }
        }

        if (LifeTimer.Expired(Runner))
        {
            Runner.Despawn(Object);
        }
    }
}
