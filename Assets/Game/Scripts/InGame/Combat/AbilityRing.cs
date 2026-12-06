using UnityEngine;

namespace Game.Combat
{
    /// <summary>Efecto visual del Estallido: un anillo que crece hasta el radio del golpe y se desvanece.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class AbilityRing : MonoBehaviour
    {
        private SpriteRenderer _renderer;
        private Transform _follow;
        private float _radius;
        private float _duration;
        private float _time;

        public static void Spawn(Transform follow, float radius, float duration = 0.3f)
        {
            var go = new GameObject("Estallido");
            go.transform.position = follow.position;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelShapes.Ring;
            sr.sortingOrder = 20;

            AbilityRing ring = go.AddComponent<AbilityRing>();
            ring._renderer = sr;
            ring._follow = follow;
            ring._radius = radius;
            ring._duration = duration;
            ring.Update();
        }

        private void Update()
        {
            _time += Time.deltaTime;
            float t = Mathf.Clamp01(_time / _duration);

            if (_follow != null) transform.position = _follow.position;

            // El sprite mide 33 px de diámetro: se escala hasta el diámetro del golpe.
            float spriteDiameter = 33f * PixelArt.Unidad;
            float scale = Mathf.Lerp(0.2f, 1f, t) * (_radius * 2f) / spriteDiameter;
            transform.localScale = new Vector3(scale, scale, 1f);

            Color c = _renderer.color;
            c.a = 1f - t * t;
            _renderer.color = c;

            if (t >= 1f) Destroy(gameObject);
        }
    }
}
