using UnityEngine;

namespace _Scripts.Player.Attack
{
    /// <summary>
    /// Arte del Arco de espinas: en reposo, medio tensado, tensado (con la flecha montada), la flecha y el icono.
    /// Está en Resources/ArteArco.asset; lo crea el menú "Blood and Essence/Armas/Añadir el arco".
    /// </summary>
    public class ArteArco : ScriptableObject
    {
        public const string Id = "arco_espinas";
        public const string Nombre = "Arco de espinas";

        public Sprite reposo;
        public Sprite tenso;
        public Sprite medio;   // cuerda a medio tensar (al empezar a cargar)
        public Sprite flecha;
        public Sprite icono;

        private static ArteArco _cargado;
        public static ArteArco Cargar() => _cargado != null ? _cargado : _cargado = Resources.Load<ArteArco>("ArteArco");
    }
}
