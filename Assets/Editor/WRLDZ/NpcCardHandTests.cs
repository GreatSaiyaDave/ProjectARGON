using System.Text;
using UnityEngine;
using WRLDZ.Presentation.ArInteraction;

namespace WRLDZ.EditorTools
{
    /// <summary>
    /// Edit-mode proof that an NPC pinch holds a card on its back face, not through it, and that the
    /// player's hand is not routed onto that path. No Play Mode.
    /// </summary>
    public static class NpcCardHandTests
    {
        public static string Run()
        {
            var log = new StringBuilder();
            Transform pinch = null;
            Transform card = null;
            try
            {
                if (NpcCardHand.RouteToBody(false, null))
                    return "FAIL  a player volume must not route to the NPC hand";
                if (NpcCardHand.RouteToBody(true, null))
                    return "FAIL  a missing carrier must not route";

                pinch = new GameObject("pinch").transform;
                pinch.position = new Vector3(3f, 1.2f, -4f);
                pinch.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
                card = GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
                card.localScale = new Vector3(0.059f, 0.086f, 0.0005f);
                var before = card.lossyScale;
                NpcCardHand.Seat(card, pinch, NpcCardHand.FaceClearM);

                if (card.parent != pinch) return "FAIL  the card was not parented to the pinch";
                var scaleErr = (card.lossyScale - before).magnitude;
                if (scaleErr > 0.0001f) return "FAIL  seating changed the card's world scale " + scaleErr;

                var height = Mathf.Abs(before.y) * ArFloatingCard.BodyLocalSize.y;
                var halfT = Mathf.Abs(before.z) * ArFloatingCard.BodyLocalSize.z * 0.5f;
                var center = pinch.position + pinch.up * NpcCardHand.GripCenterRise(height) + pinch.forward * (halfT + NpcCardHand.FaceClearM);
                var centerErr = (card.position - center).magnitude;
                if (centerErr > 0.0005f) return "FAIL  the card centre is not on the grip " + centerErr;

                // the pinch is behind the back face, not inside the card
                var back = card.position - card.forward * halfT;
                var into = Vector3.Dot(pinch.position - back, card.forward);
                if (into > 0.0001f) return "FAIL  the pinch is inside the card " + into;
                if (Mathf.Abs(-into - NpcCardHand.FaceClearM) > 0.0005f)
                    return "FAIL  the pinch is not on the back face " + into;

                var mid = NpcCardHand.Arc(Vector3.zero, Vector3.right, Vector3.up, 0.5f, 0.07f);
                if (mid.y < 0.06f) return "FAIL  the carry arc does not rise over the plate " + mid;

                // draw→look and place overhead arcs must clear the plate / fan (DRAW-HAND-DISK-1209)
                var look = NpcCardHand.Arc(Vector3.zero, new Vector3(0.14f, 0.22f, 0.10f), Vector3.up, 0.5f, 0.05f);
                if (look.y < 0.10f) return "FAIL  the draw look arc stays too low " + look;
                var overhead = NpcCardHand.Arc(Vector3.zero, Vector3.forward * 0.3f, Vector3.up, 0.5f, 0.34f);
                if (overhead.y < 0.30f) return "FAIL  the place overhead arc does not clear " + overhead;

                var grip = NpcCardHand.GripForPose(center, pinch.rotation, before);
                if ((grip - pinch.position).magnitude > 0.001f)
                    return "FAIL  the grip point does not land on the pinch " + (grip - pinch.position).magnitude;

                log.Append("ok  pinch holds the card on its back face, draw/place arcs clear, player path is not routed");
                return log.ToString();
            }
            finally
            {
                if (card != null) Object.DestroyImmediate(card.gameObject);
                if (pinch != null) Object.DestroyImmediate(pinch.gameObject);
            }
        }
    }
}
