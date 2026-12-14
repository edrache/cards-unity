using UnityEngine;

namespace OsrDungeon
{
    /// <summary>Paired joints in aim-local XY. All art is seen from directly above.</summary>
    internal sealed class DelverLimbs
    {
        private readonly SpriteRenderer shoulder, sleeve, forearm, thigh, shin, boot;
        private readonly float side;
        private readonly Transform glove;

        public DelverLimbs(Transform rig, Transform hand, float side, Material material, DelverProfile.Parts parts)
        {
            this.side = side;
            // Rotate the glove independently of the grip that carries the lantern or pole.
            var fingers = hand.GetComponentInChildren<SpriteRenderer>();
            glove = fingers.transform;
            fingers.flipX = side > 0;
            string prefix = side < 0 ? "Left " : "Right ";
            thigh = Make(rig, material, prefix + "Thigh", parts.thigh, 3);
            shin = Make(rig, material, prefix + "Shin", parts.shin, 3);
            boot = Make(rig, material, prefix + "Boot", parts.boot, 2);
            sleeve = Make(rig, material, prefix + "Sleeve", parts.sleeve, 4);
            forearm = Make(rig, material, prefix + "Forearm", parts.bracer, 5);
            shoulder = Make(rig, material, prefix + "Pauldron", parts.pauldron, 7);
        }

        internal static SpriteRenderer Make(Transform parent, Material material, string name, Sprite sprite, int order)
        {
            var part = new GameObject(name).AddComponent<SpriteRenderer>();
            part.transform.SetParent(parent, false);
            part.sharedMaterial = material;
            part.sprite = sprite;
            part.sortingOrder = order;
            part.drawMode = SpriteDrawMode.Sliced;
            return part;
        }

        public void Pose(Transform torso, Transform hand, Vector2 travel, float phase, float weight,
            KnockdownPose fall, Color tint)
        {
            float down = fall.Prone;
            Vector2 origin = torso.localPosition;
            Vector2 anchor = origin + (Vector2)(torso.localRotation * new Vector3(side * .163f, .055f * down));
            Vector2 wrist = hand.localPosition;
            Vector2 elbow = (anchor + wrist) * .5f +
                new Vector2(side * Mathf.Lerp(.113f, .062f, fall.Brace), -.126f + .109f * down);
            // The hand sprite points down, with the cuff at its upper edge.
            Vector2 forearmAxis = wrist - elbow;
            glove.localRotation = Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.down, forearmAxis));
            glove.localPosition = (Vector3)(forearmAxis.normalized * -.026f);
            Span(sleeve, anchor, elbow, .149f, tint);
            Span(forearm, elbow, wrist - forearmAxis.normalized * .046f, .126f, tint);
            Place(shoulder, anchor, Vector2.one * .186f, torso.localRotation, tint);

            // The stance foot travels backwards in local space while the other passes it.
            float stride = -side * Mathf.Sin(phase) * weight;
            float lift = Mathf.Max(0, -side * Mathf.Cos(phase)) * weight * (1f - down);
            Vector2 hip = origin + new Vector2(side * .082f, -.072f - .105f * down);
            Vector2 standing = new Vector2(side * .112f, -.104f) + travel * (stride * .172f);
            Vector2 ankle = Vector2.Lerp(standing, new Vector2(side * .147f - .046f, -.494f + side * .048f), down);
            Vector2 knee = (hip + ankle) * .5f + new Vector2(side * (.028f + lift * .046f + down * (side > 0 ? .086f : .012f)),
                .045f * (1 - down) + lift * .064f);
            Span(thigh, hip, knee, .136f, tint);
            // The boot pivots inside the collar, one third of its length behind the centre.
            // Use opposite arcs on the two sides so neither foot flips at the 180 degree boundary.
            float toe = -Mathf.Asin(Mathf.Clamp(travel.x, -1, 1)) * Mathf.Rad2Deg * .5f * weight - side * 7f;
            float shinAngle = Vector2.SignedAngle(Vector2.down, ankle - knee);
            float proneToe = -side * 180f + shinAngle + side * 12f;
            Quaternion rotation = Quaternion.Euler(0, 0, Mathf.Lerp(toe, proneToe, down));
            Vector2 size = new Vector2(.108f, .177f) * (1 + lift * .14f);
            Vector2 toeAxis = rotation * Vector2.up;
            Place(boot, ankle + toeAxis * (.31f * size.y), size, rotation, tint);
            Span(shin, knee, ankle + toeAxis * .012f, .109f, tint);
        }

        private static void Span(SpriteRenderer part, Vector2 from, Vector2 to, float width, Color tint)
        {
            Vector2 axis = to - from;
            Place(part, (from + to) * .5f, new Vector2(width, axis.magnitude + width * .7f),
                Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.down, axis)), tint);
        }

        private static void Place(SpriteRenderer part, Vector2 at, Vector2 size, Quaternion rotation, Color tint)
        {
            part.transform.localPosition = at;
            part.transform.localRotation = rotation;
            part.size = size;
            part.color = tint;
        }
    }
}
