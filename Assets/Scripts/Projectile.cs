using Fusion;
using UnityEngine;

//missile that flies forward and destroys enemy drones
public class Projectile : NetworkBehaviour
{
    [SerializeField] private float speed = 10f;
    [SerializeField] private float lifetime = 2f;
    [SerializeField] private float hitRadius = 0.6f;
    [SerializeField] private SpriteRenderer visual;
    //5 missiles that match the 5 ship colors
    [SerializeField] private Sprite[] missileSprites;

    [Networked] private TickTimer LifeTimer { get; set; }

    //character index of the shooter
    [Networked, OnChangedRender(nameof(ColorChanged))]
    public int ColorIndex { get; set; }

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

    public override void FixedUpdateNetwork()
    {
        //only the shooter moves it
        if (!HasStateAuthority)
        {
            return;
        }

        transform.position += transform.up * speed * Runner.DeltaTime;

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
