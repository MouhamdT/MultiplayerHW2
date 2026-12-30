using System.Collections.Generic;
using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

//the ship the player controls and NetworkTransform syncs it
public class PlayerCharacter : NetworkBehaviour
{
    public static readonly Color[] Colors =
    {
        new Color(0.90f, 0.30f, 0.30f), //red
        new Color(0.30f, 0.60f, 0.95f), //blue
        new Color(0.35f, 0.80f, 0.40f), //green
        new Color(0.95f, 0.85f, 0.30f), //yellow
        new Color(0.70f, 0.40f, 0.90f), //purple
        new Color(0.95f, 0.55f, 0.20f), //orange
        new Color(0.30f, 0.85f, 0.85f), //cyan
        new Color(0.95f, 0.50f, 0.75f), //pink
        new Color(0.60f, 0.45f, 0.30f), //brown
        new Color(0.85f, 0.85f, 0.85f)  //white
    };

    //missiles look through this list instead of using GetComponent
    public static readonly List<PlayerCharacter> All = new List<PlayerCharacter>();

    [SerializeField] private SpriteRenderer body;
    [SerializeField] private SpriteRenderer ring;
    //one ship per character in the same order as the buttons
    [SerializeField] private Sprite[] shipSprites;
    [SerializeField] private TMP_Text nameLabel;
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float turnSpeed = 720f;
    [SerializeField] private Vector2 arenaHalfSize = new Vector2(8.5f, 4.5f);
    [SerializeField] private float labelHeight = 1.6f;

    [Header("Spawning")]
    [SerializeField] private Block blockPrefab;
    [SerializeField] private Projectile projectilePrefab;
    [SerializeField] private float spawnDistance = 1.5f;
    [SerializeField] private int maxBlocks = 5;
    [SerializeField] private float blockSpacing = 1f;
    [SerializeField] private float shootCooldown = 0.3f;

    [Header("Health")]
    [SerializeField] private int maxHp = 5;
    //ship size plus some extra for the network delay
    [SerializeField] private float maxHitDistance = 3.5f;
    [SerializeField] private Collider2D hitCollider;
    [SerializeField] private NetworkTransform networkTransform;
    [SerializeField] private Transform hpBar;
    [SerializeField] private Transform hpFill;
    [SerializeField] private float hpBarHeight = 0.98f;

    [Networked, OnChangedRender(nameof(CharacterChanged))]
    public int CharacterIndex { get; set; }

    [Networked, OnChangedRender(nameof(HpChanged))]
    public int Hp { get; set; }

    //in shared mode the state authority is the player who controls the ship
    public PlayerRef Owner => Object.StateAuthority;

    private bool isSpawned;
    private bool pressedBlock;
    private bool pressedShoot;
    private TickTimer shootTimer;
    private Vector3 startPosition;

    public override void Spawned()
    {
        isSpawned = true;
        All.Add(this);
        startPosition = transform.position;

        if (HasStateAuthority)
        {
            Hp = maxHp;
        }

        UpdateLook();
        HpChanged();
        PlayerInfo.OnAnyInfoChanged += UpdateLook;
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        isSpawned = false;
        All.Remove(this);
        PlayerInfo.OnAnyInfoChanged -= UpdateLook;
    }

    //space places a drone and f shoots
    //only saves the key press here because spawning has to happen on the network tick
    private void Update()
    {
        if (!isSpawned || !HasStateAuthority || ChatUI.IsTyping || IsRoundOver())
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        //never set back to false here or we lose a press when no tick ran this frame
        if (keyboard.spaceKey.wasPressedThisFrame)
        {
            pressedBlock = true;
        }
        if (keyboard.fKey.wasPressedThisFrame)
        {
            pressedShoot = true;
        }
    }

    public override void FixedUpdateNetwork()
    {
        //only the owner controls it and the others get it from the network
        if (!HasStateAuthority || ChatUI.IsTyping || IsRoundOver())
        {
            return;
        }

        if (pressedBlock)
        {
            pressedBlock = false;
            PlaceBlock();
        }

        if (pressedShoot)
        {
            pressedShoot = false;
            Shoot();
        }

        Move();
    }

    //each player has a limited amount of blocks and they cant be stacked on each other
    private void PlaceBlock()
    {
        Vector3 spawnPosition = GetSpawnPosition();
        if (Block.CountOwnedBy(Object.StateAuthority) >= maxBlocks || !Block.IsSpotFree(spawnPosition, blockSpacing))
        {
            return;
        }

        Block block = Runner.Spawn(blockPrefab, spawnPosition, Quaternion.identity);
        block.ColorIndex = CharacterIndex;
    }

    //small cooldown so the player cant spam projectiles
    private void Shoot()
    {
        if (!shootTimer.ExpiredOrNotRunning(Runner))
        {
            return;
        }

        shootTimer = TickTimer.CreateFromSeconds(Runner, shootCooldown);
        Projectile projectile = Runner.Spawn(projectilePrefab, GetSpawnPosition(), transform.rotation);
        projectile.ColorIndex = CharacterIndex;
    }

    //a bit in front of the ship
    private Vector3 GetSpawnPosition()
    {
        return transform.position + transform.up * spawnDistance;
    }

    private void Move()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        Vector2 direction = Vector2.zero;
        if (keyboard.wKey.isPressed) direction.y += 1;
        if (keyboard.sKey.isPressed) direction.y -= 1;
        if (keyboard.dKey.isPressed) direction.x += 1;
        if (keyboard.aKey.isPressed) direction.x -= 1;

        if (direction == Vector2.zero)
        {
            return;
        }
        direction.Normalize();

        Vector3 position = transform.position + (Vector3)(direction * moveSpeed * Runner.DeltaTime);
        position.x = Mathf.Clamp(position.x, -arenaHalfSize.x, arenaHalfSize.x);
        position.y = Mathf.Clamp(position.y, -arenaHalfSize.y, arenaHalfSize.y);
        transform.position = position;

        //turn to where we move and -90 because the sprite points up
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        Quaternion target = Quaternion.Euler(0f, 0f, angle);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Runner.DeltaTime);
    }

    public static PlayerCharacter FindByCollider(Collider2D other)
    {
        foreach (PlayerCharacter ship in All)
        {
            if (ship.hitCollider == other)
            {
                return ship;
            }
        }
        return null;
    }

    public void RequestHit(Vector3 hitPosition)
    {
        RPC_TakeHit(hitPosition);
    }

    //the shooter asks and only the owner of the ship changes his own hp
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_TakeHit(Vector3 hitPosition, RpcInfo info = default)
    {
        //checked on our own computer so nobody can hit us from far away
        bool isTooFar = Vector2.Distance(hitPosition, transform.position) > maxHitDistance;

        //invoke local means we sent it to ourselves
        if (isTooFar || info.IsInvokeLocal || IsRoundOver())
        {
            return;
        }

        Hp--;
        if (Hp <= 0)
        {
            Respawn();
        }
    }

    //back to the start with full hp
    private void Respawn()
    {
        Hp = maxHp;
        networkTransform.Teleport(startPosition);
    }

    //runs for everyone when the synced hp changes
    private void HpChanged()
    {
        hpFill.localScale = new Vector3((float)Hp / maxHp, 1f, 1f);
    }

    private void LateUpdate()
    {
        //keep the name and the hp bar straight above the ship
        nameLabel.transform.rotation = Quaternion.identity;
        nameLabel.transform.position = transform.position + Vector3.up * labelHeight;
        hpBar.rotation = Quaternion.identity;
        hpBar.position = transform.position + Vector3.up * hpBarHeight;
    }

    //nothing works after the round ended
    private bool IsRoundOver()
    {
        return GameManager.Instance != null && GameManager.Instance.RoundOver;
    }

    private void CharacterChanged()
    {
        UpdateLook();
    }

    private void UpdateLook()
    {
        //ring and name show the players color
        Color color = Colors[Mathf.Clamp(CharacterIndex, 0, Colors.Length - 1)];
        body.sprite = shipSprites[Mathf.Clamp(CharacterIndex, 0, shipSprites.Length - 1)];
        ring.color = color;
        nameLabel.color = color;
        nameLabel.text = PlayerInfo.GetNickname(Object.StateAuthority);
    }
}
