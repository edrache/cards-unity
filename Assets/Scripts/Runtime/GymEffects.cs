using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OsrDungeon
{
    /// <summary>Reuse the track and fire pools, their timing and their light strengths in the 3D renderer.</summary>
    internal sealed class GymEffects
    {
        private readonly Gym3D gym;
        private readonly Transform flame;
        private readonly DelverAim observer;
        private readonly List<(SpriteRenderer source, Transform fire)> fires = new();
        private readonly List<(Light2D source, Light glow)> lights = new();
        private readonly List<MeshRenderer> prints = new();
        private readonly MaterialPropertyBlock paint = new();
        private readonly Mesh boot, streak;

        internal GymEffects(Gym3D gym, Delver3D player, DelverAim observer)
        {
            this.gym = gym;
            this.observer = observer;
            flame = player.FlameModel;
            gym.GetComponentInChildren<TrackField>().Effects = this;
            gym.GetComponentInChildren<FireField>().Effects = this;
            boot = gym.MeshFor("Print");
            streak = gym.MeshFor("Smear");
            var burning = player.GetComponent<DelverBurning>();
            AddFire(burning.Flame, new Vector3(0, .13f, -.21f));
            AddLight(burning.FireLight);
            AddLight(player.GetComponent<DelverTeleport>().Flash);
        }

        internal void Print(int i, SpriteRenderer source, bool smear)
        {
            if (i == prints.Count)
            {
                source.forceRenderingOff = true;
                var stamp = gym.Place("Print", source.transform);
                stamp.localRotation = Quaternion.AngleAxis(180, Vector3.forward) * Dungeon3D.Upright;
                stamp.localPosition = Vector3.back * .021f;
                var renderer = stamp.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                prints.Add(renderer);
            }
            var part = prints[i];
            part.enabled = Vector2.Distance(observer.transform.position, source.transform.position) < 9;
            if (!part.enabled) return;
            part.GetComponent<MeshFilter>().sharedMesh = smear ? streak : boot;
            var color = source.color;
            float fade = Mathf.Sqrt(color.a);
            part.transform.localScale = new Vector3(source.flipX ? -fade : fade, 1, fade);
            paint.SetColor("_BaseColor", Color.Lerp(Color.gray, color, fade));
            part.SetPropertyBlock(paint);
        }

        internal void HidePrints(int from, int to)
        {
            for (int i = from; i < to; i++) prints[i].enabled = false;
        }

        internal void Scorch(SpriteRenderer source)
        {
            source.forceRenderingOff = true;
            var ash = gym.Place("Scorch", source.transform);
            ash.localScale = new Vector3(.69f, 1, .9f);
            ash.localPosition = Vector3.back * .019f;
        }

        internal void ShowFlame(SpriteRenderer source, SpriteRenderer ground)
        {
            if (source.forceRenderingOff) return;
            ground.forceRenderingOff = true;
            AddFire(source, new Vector3(0, .11f, -.035f));
        }

        private void AddFire(SpriteRenderer source, Vector3 offset)
        {
            source.forceRenderingOff = true;
            var cluster = new GameObject("Embers").transform;
            cluster.SetParent(source.transform, false);
            cluster.localPosition = offset;
            var rng = new System.Random(271 + fires.Count * 79);
            cluster.localRotation = Quaternion.AngleAxis(rng.Next(360), Vector3.forward);
            for (int i = -1; i <= 1; i++)
            {
                var tongue = Object.Instantiate(flame, cluster, false);
                tongue.SetLocalPositionAndRotation(new Vector3(i * .126f, rng.Next(-9, 10) * .01f, 0),
                    Quaternion.Euler(0, 0, i * 120) * Quaternion.AngleAxis(180, Vector3.up));
                tongue.localScale = new Vector3(1.31f, 1.31f, rng.Next(68, 182) * .01f);
                tongue.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            fires.Add((source, cluster));
        }

        internal void AddLight(Light2D source)
        {
            var glow = new GameObject("Fire glow").AddComponent<Light>();
            glow.transform.SetParent(source.transform, false);
            glow.transform.localPosition = Vector3.back * .58f;
            glow.type = LightType.Point;
            lights.Add((source, glow));
        }

        internal void Update()
        {
            foreach (var (source, cluster) in fires)
            {
                cluster.gameObject.SetActive(source.enabled);
                if (source.enabled)
                {
                    float lift = Mathf.PerlinNoise(source.transform.position.x * 17, Time.time * 6);
                    cluster.localScale = new Vector3(1, 1, .63f + lift * .79f);
                }
            }
            foreach (var (source, glow) in lights)
            {
                glow.enabled = source.enabled && Vector2.Distance(observer.transform.position, source.transform.position) < 8
                    && observer.HasClearPath(source.transform.position);
                if (!glow.enabled) continue;
                glow.range = source.pointLightOuterRadius * .62f;
                glow.intensity = source.intensity * 1.12f;
                glow.color = source.color;
            }
        }
    }
}
