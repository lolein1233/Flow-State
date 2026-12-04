using UnityEngine;

internal sealed class SkateBoardVisual
{
    // The prefab's pivot is at the centre of the riding surface.
    const float DeckHeight = 0.1625f;
    const float SoleClearance = 0.005f;

    readonly Transform hips;
    readonly Transform frontAnkle;
    readonly Transform rearAnkle;
    readonly Transform frontSole;
    readonly Transform rearSole;
    readonly GameObject board;

    SkateBoardVisual(Transform player, Transform hips, Transform frontAnkle, Transform rearAnkle,
        Transform frontSole, Transform rearSole, GameObject prefab)
    {
        this.hips = hips;
        this.frontAnkle = frontAnkle;
        this.rearAnkle = rearAnkle;
        this.frontSole = frontSole;
        this.rearSole = rearSole;
        // Keep the deck at its authored world size even when a player visual is scaled.
        board = Object.Instantiate(prefab, player, false);
        Vector3 parentScale = board.transform.parent.lossyScale;
        board.transform.localScale = new Vector3(1f / parentScale.x, 1f / parentScale.y, 1f / parentScale.z);
        board.SetActive(false);
    }

    internal static SkateBoardVisual TryCreate(Animator animator, Transform player)
    {
        Transform front = null;
        Transform rear = null;
        foreach (Transform joint in animator.GetComponentsInChildren<Transform>(true))
        {
            if (joint.name == "mixamorig:LeftFoot") front = joint;
            if (joint.name == "mixamorig:RightFoot") rear = joint;
        }

        var hips = animator.transform.Find("mixamorig:Hips");
        var frontSole = front ? front.Find("mixamorig:LeftToeBase") : null;
        var rearSole = rear ? rear.Find("mixamorig:RightToeBase") : null;
        var prefab = Resources.Load<GameObject>("FlowstateSkateBoard");
        return prefab && hips && frontSole && rearSole
            ? new SkateBoardVisual(player, hips, front, rear, frontSole, rearSole, prefab)
            : null;
    }

    internal void Hide()
    {
        if (board) board.SetActive(false);
    }

    internal void Follow(Transform player, bool grounded, bool olliePose, float bottom, Vector3 groundNormal)
    {
        if (!board || !hips || !frontSole || !rearSole) return;

        Vector3 up = grounded ? groundNormal : Vector3.up;
        Vector3 forward = Vector3.ProjectOnPlane(player.forward, up);
        Vector3 deck = player.position;
        deck.y = bottom + DeckHeight;

        if (!grounded && olliePose)
        {
            Vector3 front = Vector3.Lerp(frontAnkle.position, frontSole.position, 0.64f);
            Vector3 rear = Vector3.Lerp(rearAnkle.position, rearSole.position, 0.64f);
            Vector3 stance = front - rear;
            Vector3 balance = Vector3.ProjectOnPlane((front + rear) * 0.5f - deck, up);
            deck += Vector3.ClampMagnitude(balance, 0.16f);
            float pitch = Mathf.Atan2(stance.y, Mathf.Max(0.25f, Vector3.Dot(stance, forward))) * Mathf.Rad2Deg;
            Quaternion tilt = Quaternion.AngleAxis(-Mathf.Clamp(pitch, -16f, 16f), player.right);
            forward = tilt * forward;
            up = tilt * up;
        }

        board.transform.SetPositionAndRotation(deck, Quaternion.LookRotation(forward, up));

        // The controller moves the board through the jump. Seat the visual rig on the deck
        // so the original clip's animated rise doesn't add a second jump height.
        float contact = Vector3.Dot(frontSole.position - deck, up);
        if (olliePose)
            contact = Mathf.Min(contact, Vector3.Dot(rearSole.position - deck, up));
        float lift = (SoleClearance - contact) / Mathf.Max(0.4f, up.y);
        hips.position += Vector3.up * lift;

        if (!board.activeSelf) board.SetActive(true);
    }
}
