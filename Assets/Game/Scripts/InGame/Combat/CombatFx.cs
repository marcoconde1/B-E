using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Efectos visuales pequeños para armas y habilidades, sin arte propio (PixelShapes):
    ///   - Estela: copia del sprite que se desvanece (corte del arma, embestida, proyectiles).
    ///   - Chispas: píxeles que salen disparados, caen un poco y se apagan (golpes, impactos, curación).
    /// Todo dura menos de medio segundo y se destruye solo.
    /// </summary>
    public static class CombatFx
    {
        // Paleta: sangre (rojo), esencia (morado) y blanco de impacto.
        public static readonly Color Sangre = new Color(0.86f, 0.16f, 0.2f, 1f);
        public static readonly Color Esencia = new Color(0.78f, 0.5f, 0.95f, 1f);
        public static readonly Color Impacto = new Color(1f, 0.96f, 0.85f, 1f);
        public static readonly Color Vida = new Color(0.55f, 0.95f, 0.5f, 1f);

        /// <summary>Copia del sprite tal como está ahora (posición, giro, escala y volteo) que se desvanece.</summary>
        public static void Estela(SpriteRenderer origen, Color tinte, float vida = 0.15f)
        {
            if (origen == null || origen.sprite == null || !origen.enabled || !origen.gameObject.activeInHierarchy) return;
            var go = new GameObject("Estela");
            Transform t = origen.transform;
            go.transform.SetPositionAndRotation(t.position, t.rotation);
            go.transform.localScale = t.lossyScale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = origen.sprite;
            sr.flipX = origen.flipX;
            sr.flipY = origen.flipY;
            sr.sortingLayerID = origen.sortingLayerID;
            sr.sortingOrder = origen.sortingOrder - 1;
            tinte.a *= 0.7f;
            sr.color = tinte;
            go.AddComponent<FxDesvanecer>().Iniciar(vida, Vector2.zero, 0f);
        }

        /// <summary>Estela de todo el personaje (todas sus piezas visibles).</summary>
        public static void EstelaCompleta(Transform raiz, Color tinte, float vida = 0.18f)
        {
            if (raiz == null) return;
            foreach (SpriteRenderer sr in raiz.GetComponentsInChildren<SpriteRenderer>())
                Estela(sr, tinte, vida);
        }

        /// <summary>Chispas que salen de un punto. arco = grados alrededor de la dirección (360 = en todas direcciones).</summary>
        public static void Chispas(Vector2 punto, Color color, int cantidad = 6, float velocidad = 3f,
            Vector2? direccion = null, float arco = 360f, float vida = 0.3f)
        {
            Vector2 baseDir = direccion?.normalized ?? Vector2.right;
            float baseAng = Mathf.Atan2(baseDir.y, baseDir.x) * Mathf.Rad2Deg;
            for (int i = 0; i < cantidad; i++)
            {
                float ang = (baseAng + Random.Range(-arco * 0.5f, arco * 0.5f)) * Mathf.Deg2Rad;
                Vector2 v = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * velocidad * Random.Range(0.6f, 1.2f);
                var go = new GameObject("Chispa");
                go.transform.position = punto;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = PixelShapes.Spark;
                sr.color = color;
                sr.sortingOrder = 25;
                go.AddComponent<FxDesvanecer>().Iniciar(vida * Random.Range(0.7f, 1.2f), v, 6f);
            }
        }

        /// <summary>Chispas que suben desde un punto (curación, carga de energía).</summary>
        public static void Subir(Vector2 punto, Color color, int cantidad = 8, float ancho = 0.5f)
        {
            for (int i = 0; i < cantidad; i++)
            {
                var go = new GameObject("Chispa");
                go.transform.position = punto + new Vector2(Random.Range(-ancho, ancho), Random.Range(-0.2f, 0.4f));
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = PixelShapes.Spark;
                sr.color = color;
                sr.sortingOrder = 25;
                go.AddComponent<FxDesvanecer>().Iniciar(Random.Range(0.35f, 0.6f), new Vector2(0f, Random.Range(1f, 2f)), -1.5f);
            }
        }
    }

    /// <summary>Mueve (con gravedad), desvanece y destruye un efecto.</summary>
    public class FxDesvanecer : MonoBehaviour
    {
        private SpriteRenderer _sr;
        private Vector2 _vel;
        private float _gravedad;
        private float _vida;
        private float _t;
        private float _alfa;

        public void Iniciar(float vida, Vector2 velocidad, float gravedad)
        {
            _sr = GetComponent<SpriteRenderer>();
            _alfa = _sr != null ? _sr.color.a : 1f;
            _vida = Mathf.Max(0.01f, vida);
            _vel = velocidad;
            _gravedad = gravedad;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _t += dt;
            _vel.y -= _gravedad * dt;
            transform.position += (Vector3)(_vel * dt);
            if (_sr != null)
            {
                Color c = _sr.color;
                c.a = _alfa * (1f - _t / _vida);
                _sr.color = c;
            }
            if (_t >= _vida) Destroy(gameObject);
        }
    }
}
