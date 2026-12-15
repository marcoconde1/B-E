using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Una tecla de los menús ("Tecla" + "Letra", p. ej. "E Comprar" o "Q Salir"): con el teclado enseña la letra y
    /// con el mando, la tecla dibujada del botón que hace lo mismo (E → A, Q → B, A / D → LB / RB, R → Y...).
    /// Si la tecla del mando es más ancha, el texto de al lado se corre a la derecha (o la tecla crece hacia la
    /// izquierda si va suelta, como la "A" de las pestañas de la tienda). La pone TeclasMando.Buscar.
    /// </summary>
    public class TeclaSegunMando : MonoBehaviour
    {
        [SerializeField, HideInInspector] private TMP_Text _letra;
        [SerializeField, HideInInspector] private Image _tecla;
        [SerializeField, HideInInspector] private Sprite _spriteTeclado;
        [SerializeField, HideInInspector] private string _teclado;
        [SerializeField, HideInInspector] private bool _aIzquierda;
        [SerializeField, HideInInspector] private float _crecido; // píxeles que ya se ensanchó

        public void Preparar(TMP_Text letra, Image tecla, bool aIzquierda)
        {
            _letra = letra;
            _tecla = tecla;
            _spriteTeclado = tecla.sprite;
            _teclado = letra.text;
            _aIzquierda = aIzquierda;
            Aplicar();
        }

        /// <summary>Cambia la letra del teclado (p. ej. la copia "C Controles" del botón "Q Volver").</summary>
        public static void CambiarLetra(GameObject boton, string letra)
        {
            var t = boton != null ? boton.GetComponent<TeclaSegunMando>() : null;
            if (t == null) return;
            t._teclado = letra;
            t.Aplicar();
        }

        private void OnEnable()
        {
            Controles.DispositivoCambiado += Aplicar;
            Aplicar();
        }

        private void OnDisable() => Controles.DispositivoCambiado -= Aplicar;

        private void Aplicar()
        {
            if (_letra == null || _tecla == null) return;
            bool mando = Controles.UsandoMando;
            string boton = TeclasMando.BotonDeMenu(_teclado);
            float ancho = _spriteTeclado != null ? _spriteTeclado.rect.width : 9f;

            _letra.text = _teclado;
            _letra.enabled = !mando;
            _tecla.sprite = mando ? TeclasMando.Sprite(boton) : _spriteTeclado;
            float crecer = mando ? TeclasMando.Ancho(boton) - ancho : 0f;
            float d = crecer - _crecido;
            if (Mathf.Approximately(d, 0f)) return;
            _crecido = crecer;

            RectTransform tecla = _tecla.rectTransform;
            tecla.sizeDelta += new Vector2(d, 0f);
            if (_aIzquierda)
            {
                tecla.anchoredPosition -= new Vector2(d, 0f);
                _letra.rectTransform.anchoredPosition -= new Vector2(d, 0f);
                return;
            }
            // Lo que está a la derecha de la tecla se corre, y el botón se ensancha.
            float borde = tecla.anchoredPosition.x;
            foreach (Transform h in transform)
                if (h != tecla && h != _letra.transform && h is RectTransform r && r.anchoredPosition.x > borde)
                    r.anchoredPosition += new Vector2(d, 0f);
            if (transform is RectTransform yo) yo.sizeDelta += new Vector2(d, 0f);
        }
    }
}
