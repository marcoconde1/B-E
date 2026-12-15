using System;
using TMPro;
using UnityEngine;

namespace Game.UI
{
    /// <summary>Un texto con dos versiones: la del teclado y la del mando (según Controles.UsandoMando).</summary>
    [RequireComponent(typeof(TMP_Text))]
    public class TextoSegunMando : MonoBehaviour
    {
        [SerializeField] private string _teclado;
        [SerializeField] private string _mando;
        private TMP_Text _texto;
        private Action<TMP_Text, string> _alCambiar;

        /// <summary>
        /// Pone el texto y lo cambia solo al pasar del teclado al mando o al revés. <paramref name="alCambiar"/> se
        /// llama después de cada cambio (p. ej. para volver a centrarlo).
        /// </summary>
        public static void Poner(TMP_Text t, string teclado, string mando, Action<TMP_Text, string> alCambiar = null)
        {
            if (t == null) return;
            var c = t.GetComponent<TextoSegunMando>();
            if (c == null) c = t.gameObject.AddComponent<TextoSegunMando>();
            c._teclado = teclado;
            c._mando = mando;
            c._alCambiar = alCambiar;
            c.Aplicar();
        }

        private void OnEnable()
        {
            Controles.DispositivoCambiado += Aplicar;
            Aplicar();
        }

        private void OnDisable() => Controles.DispositivoCambiado -= Aplicar;

        private void Aplicar()
        {
            if (_texto == null) _texto = GetComponent<TMP_Text>();
            if (_texto == null || _teclado == null) return;
            string txt = Controles.UsandoMando ? _mando : _teclado;
            _texto.text = txt;
            _alCambiar?.Invoke(_texto, txt);
        }
    }
}
