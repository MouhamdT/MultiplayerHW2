using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

//the character a player controls, position and rotation are synced by the NetworkTransform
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

    [SerializeField] private SpriteRenderer body;
    [SerializeField] private TMP_Text nameLabel;
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float turnSpeed = 720f;
    [SerializeField] private Vector2 arenaHalfSize = new Vector2(8.5f, 4.5f);
    [SerializeField] private float labelHeight = 1.6f;

    [Networked, OnChangedRender(nameof(CharacterChanged))]
    public int CharacterIndex { get; set; }

    public override void Spawned()
    {
        UpdateLook();
        PlayerInfo.OnAnyInfoChanged += UpdateLook;
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        PlayerInfo.OnAnyInfoChanged -= UpdateLook;
    }

    public override void FixedUpdateNetwork()
    {
        //only the owner moves his character, everyone else gets it from the NetworkTransform
        if (!HasStateAuthority || ChatUI.IsTyping)
        {
            return;
        }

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

        //face the way we move, the sprite points up so we take 90 off
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        Quaternion target = Quaternion.Euler(0f, 0f, angle);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Runner.DeltaTime);
    }

    private void LateUpdate()
    {
        //keep the name straight and above the head even when the character rotates
        nameLabel.transform.rotation = Quaternion.identity;
        nameLabel.transform.position = transform.position + Vector3.up * labelHeight;
    }

    private void CharacterChanged()
    {
        UpdateLook();
    }

    private void UpdateLook()
    {
        //the name gets the same unique color as the body
        Color color = Colors[Mathf.Clamp(CharacterIndex, 0, Colors.Length - 1)];
        body.color = color;
        nameLabel.color = color;
        nameLabel.text = PlayerInfo.GetNickname(Object.StateAuthority);
    }
}
