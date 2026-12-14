using TGFramework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Audio
{
    /// <summary>
    /// Música y efectos del juego, sobre el AudioSystem de TGFramework.
    ///
    /// Cómo poner audio (no hace falta tocar código):
    ///   1. Mete los archivos en Assets/Game/Audio/Musica y Assets/Game/Audio/Sfx, con el nombre de su clave
    ///      (por ejemplo "zona1.mp3", "salto.wav"). Las claves están abajo, en Musica.* y Sfx.*.
    ///   2. Menú Blood and Essence → Audio → Preparar audio. Rellena la base de datos con los archivos encontrados.
    /// Lo que no tenga archivo simplemente no suena.
    ///
    /// El AudioSystem se crea solo al arrancar (Resources/Audio/AudioSystem) y la música cambia sola con la escena
    /// y con los jefes. Los volúmenes salen de Opciones (GameSettings).
    /// </summary>
    public static class Sonido
    {
        public const string ColeccionMusica = "Musica";
        public const string ColeccionSfx = "Sfx";

        /// <summary>
        /// Claves de música. La del menú suena también en la historia, en el Hub y al vencer a un jefe.
        /// </summary>
        public static class Musica
        {
            public const string Menu = "menu";
            public const string Zona1 = "zona1";
            public const string Zona2 = "zona2";
            public const string Jefe = "jefe";
            public static readonly string[] Todas = { Menu, Zona1, Zona2, Jefe };
        }

        /// <summary>Claves de efectos.</summary>
        public static class Sfx
        {
            public const string Ataque = "ataque";
            public const string AtaqueFuerte = "ataque_fuerte";
            public const string GolpeEnemigo = "golpe_enemigo";
            public const string Bloqueo = "bloqueo";
            public const string MuerteEnemigo = "muerte_enemigo";
            public const string Explosion = "explosion";
            public const string DanoJugador = "dano_jugador";
            public const string MuerteJugador = "muerte_jugador";
            public const string Salto = "salto";
            public const string Dash = "dash";
            public const string Cristal = "cristal";
            public const string Esencia = "esencia";
            public const string Pocion = "pocion";
            public const string Habilidad = "habilidad";
            public const string GolpeJefe = "golpe_jefe";
            public const string MuerteJefe = "muerte_jefe";
            public const string Compra = "compra";
            public const string ArmaduraRota = "armadura_rota";
            /// <summary>
            /// Armas con sonido de ataque propio: "ataque_&lt;arma&gt;" y "ataque_fuerte_&lt;arma&gt;"
            /// (por ejemplo "ataque_hacha_verdugo.wav"). Si falta, suena "ataque" / "ataque_fuerte".
            /// </summary>
            public static readonly string[] Armas =
                { "espada_sangre", "dagas_gemelas", "hacha_verdugo", "lanza_hueso", "guadana_maldita", "arco_espinas" };

            /// <summary>
            /// Enemigos y jefes con sonidos propios: "golpe_&lt;enemigo&gt;" (le das), "muerte_&lt;enemigo&gt;" y
            /// "ataque_&lt;enemigo&gt;" (ataca). El nombre sale del prefab: Enemy_MironElite → miron_elite.
            /// </summary>
            public static readonly string[] Enemigos =
            {
                "miron", "oyente", "centinela", "mago_explosivo",
                // Los de la Zona 2 (miron_elite, gran_oyente, centinela_corrupto, mago_caos) comparten los de su
                // enemigo base (ver EnemigoBase); si algún día se les pone un archivo propio, se añade aquí.
                "caballero_acorazado", "carcelero", "inquisidor_ciego", "rey_maldito",
            };

            /// <summary>Pasos del jugador al caminar: se elige uno al azar ("paso_1", "paso_2", "paso_3").</summary>
            public static readonly string[] Pasos = { "paso_1", "paso_2", "paso_3", "paso_4", "paso_5", "paso_6", "paso_7", "paso_8" };

            /// <summary>Saltos: una variante al azar ("salto_1" … "salto_6"); si no hay, "salto".</summary>
            public static readonly string[] Saltos = { "salto_1", "salto_2", "salto_3", "salto_4", "salto_5", "salto_6" };

            /// <summary>Recoger cristales: una variante al azar (cortas, para cuando caen muchos).</summary>
            public static readonly string[] Cristales = { "cristal_1", "cristal_2", "cristal_3", "cristal_4", "cristal_5" };

            /// <summary>Cada habilidad con su sonido: "habilidad_&lt;id&gt;". Si falta, suena "habilidad".</summary>
            public static readonly string[] Habilidades =
                { "disparo_corrupcion", "embestida_sangrienta", "estallido", "drenar", "lluvia_cristales" };

            /// <summary>Menús: mover la selección, pulsar y volver (SonidosMenu).</summary>
            public const string UiMover = "ui_mover", UiAceptar = "ui_aceptar", UiVolver = "ui_volver";

            /// <summary>Cada letra que se escribe en la historia.</summary>
            public const string HistoriaLetra = "historia_letra";

            /// <summary>Habilidades de los jefes: suenan al hacerlas, te den o no.</summary>
            public const string CarceleroMazo = "jefe_carcelero_mazo", CarceleroCadena = "jefe_carcelero_cadena",
                CarceleroEnganche = "jefe_carcelero_enganche",
                CaballeroGolpe = "jefe_caballero_golpe", CaballeroCarga = "jefe_caballero_carga",
                CaballeroEmbestida = "jefe_caballero_embestida", CaballeroChoque = "jefe_caballero_choque",
                InquisidorBarrido = "jefe_inquisidor_barrido", InquisidorSalto = "jefe_inquisidor_salto",
                InquisidorAterrizaje = "jefe_inquisidor_aterrizaje",
                ReyTajo = "jefe_rey_tajo", ReyTajoFinal = "jefe_rey_tajo_final", ReyDisparo = "jefe_rey_disparo",
                ReyLluvia = "jefe_rey_lluvia", ReyCristal = "jefe_rey_cristal", ReyFase2 = "jefe_rey_fase2";

            public static readonly string[] Jefes =
            {
                CarceleroMazo, CarceleroCadena, CarceleroEnganche,
                CaballeroGolpe, CaballeroCarga, CaballeroEmbestida, CaballeroChoque,
                InquisidorBarrido, InquisidorSalto, InquisidorAterrizaje,
                ReyTajo, ReyTajoFinal, ReyDisparo, ReyLluvia, ReyCristal, ReyFase2,
            };

            /// <summary>Enemigos que avisan al detectarte con "alerta_&lt;enemigo&gt;" (variante de su ataque).</summary>
            public static readonly string[] EnemigosConAlerta = { "miron", "oyente", "centinela", "mago_explosivo" };

            /// <summary>Acciones de cada enemigo, en el orden en que se registran.</summary>
            public static readonly string[] AccionesEnemigo = { "golpe", "muerte", "ataque" };

            public static string AtaqueDe(string arma, bool fuerte) => (fuerte ? AtaqueFuerte : Ataque) + "_" + arma;

            /// <summary>Golpes 2 y 3 del combo: "ataque_&lt;arma&gt;_2" y "_3" (el 1 es "ataque_&lt;arma&gt;").</summary>
            public static string AtaqueDe(string arma, int golpe) => golpe <= 1 ? AtaqueDe(arma, false) : $"{Ataque}_{arma}_{golpe}";

            public static readonly string[] Todas = Unir(new[]
            {
                Ataque, AtaqueFuerte, GolpeEnemigo, Bloqueo, MuerteEnemigo, Explosion, DanoJugador, MuerteJugador,
                Salto, Dash, Cristal, Esencia, Pocion, Habilidad, GolpeJefe, MuerteJefe, Compra, ArmaduraRota,
            });

            private static string[] Unir(string[] generales)
            {
                var todas = new System.Collections.Generic.List<string>(generales);
                foreach (string arma in Armas)
                {
                    todas.Add(AtaqueDe(arma, false));
                    todas.Add(AtaqueDe(arma, 2));
                    todas.Add(AtaqueDe(arma, 3));
                    todas.Add(AtaqueDe(arma, true));
                }
                foreach (string enemigo in Enemigos)
                    foreach (string accion in AccionesEnemigo)
                        todas.Add(accion + "_" + enemigo);
                foreach (string enemigo in EnemigosConAlerta)
                    todas.Add("alerta_" + enemigo);
                todas.AddRange(Pasos);
                todas.AddRange(Cristales);
                todas.AddRange(Saltos);
                foreach (string h in Habilidades)
                    todas.Add("habilidad_" + h);
                todas.AddRange(Jefes);
                todas.Add(UiMover); todas.Add(UiAceptar); todas.Add(UiVolver); todas.Add(HistoriaLetra);
                return todas.ToArray();
            }
        }

        private static string musicaActual;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Iniciar()
        {
            musicaActual = null;
            if (AudioSystem.Instance == null)
            {
                var prefab = Resources.Load<GameObject>("Audio/AudioSystem");
                if (prefab != null) Object.Instantiate(prefab).name = "AudioSystem";
            }
            SceneManager.sceneLoaded -= AlCargarEscena;
            SceneManager.sceneLoaded += AlCargarEscena;
            PausaEntrePistas.Crear(); // silencio de unos segundos al acabar cada vuelta de la música
        }

        /// <summary>
        /// Música de la primera escena. sceneLoaded no siempre avisa de la escena con la que arranca el juego
        /// (en el editor, con "Enter Play Mode Options" sin recargar el dominio), así que se pide aquí también.
        /// Si ya la pidió AlCargarEscena, no se repite (PonerMusica ignora la misma clave).
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MusicaInicial()
        {
            AsegurarOyente();
            PonerMusica(MusicaDeEscena(SceneManager.GetActiveScene().name));
        }

        private static void AlCargarEscena(Scene escena, LoadSceneMode modo)
        {
            if (modo != LoadSceneMode.Single) return;
            AsegurarOyente();
            PonerMusica(MusicaDeEscena(escena.name));
        }

        /// <summary>Sin AudioListener no se oye nada: si la escena no tiene, se le pone a su cámara.</summary>
        private static void AsegurarOyente()
        {
            if (Object.FindAnyObjectByType<AudioListener>() != null) return;
            Camera cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
            if (cam != null) cam.gameObject.AddComponent<AudioListener>();
            else Debug.LogWarning("[Audio] La escena no tiene cámara ni AudioListener: no se oirá nada.");
        }

        /// <summary>Qué música suena en cada escena (por nombre de escena).</summary>
        public static string MusicaDeEscena(string escena)
        {
            string n = escena.ToLowerInvariant().Replace(" ", "");
            // Menú, historia y Hub comparten la música del menú (no se corta al pasar de una a otra).
            if (n.Contains("menu") || n.Contains("historia") || n.Contains("hub")) return Musica.Menu;
            // Zona 2 con su música; si aún no tiene archivo, suena la de la Zona 1.
            if (n.Contains("zona2")) return ExisteMusica(Musica.Zona2) ? Musica.Zona2 : Musica.Zona1;
            return Musica.Zona1; // Zona 1, DemoScene y cualquier nivel
        }

        /// <summary>Cambia la música con un fundido. Si es la misma que suena, no la reinicia; si no hay archivo, la apaga.</summary>
        public static void PonerMusica(string clave, float fundido = 1f)
        {
            if (clave == musicaActual) return;
            musicaActual = clave;
            if (Hay(ColeccionMusica, clave)) AudioSystem.PlayMusic(ColeccionMusica, clave, fundido);
            else AudioSystem.StopMusic(fundido);
        }

        /// <summary>Vuelve a la música de la escena actual (por ejemplo, al acabar un jefe).</summary>
        public static void MusicaDeLaEscena(float fundido = 1.5f) =>
            PonerMusica(MusicaDeEscena(SceneManager.GetActiveScene().name), fundido);

        /// <summary>
        /// Ataque con un arma: su sonido propio ("ataque_hacha_verdugo"); si no tiene, el cargado sin arma propia usa
        /// el normal del arma, y si tampoco, el genérico ("ataque_fuerte" / "ataque").
        /// </summary>
        public static void Ataque(string arma, bool fuerte, int golpe = 1)
        {
            if (!string.IsNullOrEmpty(arma))
            {
                // Cada golpe del combo con su variante (más aguda el 2, más grave el remate); si falta, la normal.
                if (!fuerte && golpe > 1 && Hay(ColeccionSfx, Sfx.AtaqueDe(arma, golpe))) { Efecto(Sfx.AtaqueDe(arma, golpe)); return; }
                if (Hay(ColeccionSfx, Sfx.AtaqueDe(arma, fuerte))) { Efecto(Sfx.AtaqueDe(arma, fuerte)); return; }
                if (fuerte && !Hay(ColeccionSfx, Sfx.AtaqueFuerte) && Hay(ColeccionSfx, Sfx.AtaqueDe(arma, false)))
                {
                    Efecto(Sfx.AtaqueDe(arma, false));
                    return;
                }
            }
            Efecto(fuerte ? Sfx.AtaqueFuerte : Sfx.Ataque);
        }

        /// <summary>
        /// Sonido de un enemigo o jefe: "golpe", "muerte" o "ataque" con su nombre ("muerte_miron_elite").
        /// Si no tiene, prueba el de su enemigo base (la élite usa el del mirón) y si no, el genérico.
        /// </summary>
        public static void DeEnemigo(GameObject enemigo, string accion, string generico)
        {
            string clave = ClaveDeEnemigo(enemigo, accion, generico);
            if (clave != null) Efecto(clave);
        }

        private static int ultimoPaso = -1, ultimoCristal = -1, ultimoSalto = -1;

        /// <summary>Un salto: variante al azar, sin repetir la anterior.</summary>
        public static void Salto() => Variante(Sfx.Saltos, ref ultimoSalto, Sfx.Salto);
        private static float siguienteCristal;

        /// <summary>Segundos mínimos entre dos sonidos de cristal (al recoger muchos de golpe no se amontonan).</summary>
        public const float PausaCristal = 0.08f;

        /// <summary>Un paso del jugador: una variante al azar, sin repetir la anterior.</summary>
        public static void Paso() => Variante(Sfx.Pasos, ref ultimoPaso);

        /// <summary>Recoger un cristal: variante al azar, y como mucho uno cada PausaCristal segundos.</summary>
        public static void Cristal()
        {
            float ahora = Time.unscaledTime;
            if (ahora < siguienteCristal && siguienteCristal - ahora <= PausaCristal) return;
            siguienteCristal = ahora + PausaCristal;
            Variante(Sfx.Cristales, ref ultimoCristal, Sfx.Cristal);
        }

        /// <summary>Una clave al azar de la lista que tenga archivo, sin repetir la anterior; si ninguna tiene, la de respaldo.</summary>
        private static void Variante(string[] claves, ref int ultimo, string respaldo = null)
        {
            int n = claves.Length;
            for (int intento = 0; intento < n; intento++)
            {
                int i = Random.Range(0, n);
                if (i == ultimo && n > 1) i = (i + 1 + Random.Range(0, n - 1)) % n;
                if (!Hay(ColeccionSfx, claves[i])) continue;
                ultimo = i;
                Efecto(claves[i]);
                return;
            }
            if (respaldo != null) Efecto(respaldo);
        }

        /// <summary>Usar una habilidad: su sonido propio ("habilidad_estallido") o, si falta, el genérico.</summary>
        public static void Habilidad(string id)
        {
            string clave = "habilidad_" + id;
            Efecto(Hay(ColeccionSfx, clave) ? clave : Sfx.Habilidad);
        }

        private static readonly System.Collections.Generic.Dictionary<GameObject, float> ultimaAlerta =
            new System.Collections.Generic.Dictionary<GameObject, float>();

        /// <summary>Segundos mínimos entre dos alertas del mismo enemigo (si te pierde y te vuelve a ver enseguida).</summary>
        public const float PausaAlerta = 4f;

        /// <summary>El enemigo acaba de detectarte: "alerta_&lt;enemigo&gt;", una vez cada PausaAlerta segundos.</summary>
        public static void Alerta(GameObject enemigo)
        {
            if (enemigo == null) return;
            if (ultimaAlerta.Count > 200) ultimaAlerta.Clear(); // enemigos de escenas anteriores
            if (ultimaAlerta.TryGetValue(enemigo, out float t) && Time.time - t < PausaAlerta && Time.time >= t) return;
            ultimaAlerta[enemigo] = Time.time;
            DeEnemigo(enemigo, "alerta", null);
        }

        /// <summary>Qué clave sonará para ese enemigo y acción (null si ninguna tiene archivo).</summary>
        public static string ClaveDeEnemigo(GameObject enemigo, string accion, string generico)
        {
            string id = IdEnemigo(enemigo);
            if (id != null)
            {
                if (Hay(ColeccionSfx, accion + "_" + id)) return accion + "_" + id;
                string base_ = EnemigoBase(id);
                if (base_ != null && Hay(ColeccionSfx, accion + "_" + base_)) return accion + "_" + base_;
            }
            return !string.IsNullOrEmpty(generico) && Hay(ColeccionSfx, generico) ? generico : null;
        }

        private static string EnemigoBase(string id)
        {
            switch (id)
            {
                case "miron_elite": return "miron";
                case "gran_oyente": return "oyente";
                case "centinela_corrupto": return "centinela";
                case "mago_caos": return "mago_explosivo";
                default: return null;
            }
        }

        /// <summary>
        /// Nombre del enemigo para sus sonidos: "Enemy_MagoExplosivo (2)(Clone)" o "MagoExplosivo" → "mago_explosivo".
        /// En las escenas muchos están renombrados sin el prefijo ("Miron", "GranOyente"), así que vale con o sin él.
        /// </summary>
        public static string IdEnemigo(GameObject enemigo)
        {
            if (enemigo == null) return null;
            string nombre = enemigo.name;
            if (nombre.StartsWith("Enemy_") || nombre.StartsWith("Jefe_")) nombre = nombre.Substring(nombre.IndexOf('_') + 1);
            var sb = new System.Text.StringBuilder();
            foreach (char c in nombre)
            {
                if (c == ' ' || c == '(') break; // " (2)" o "(Clone)"
                if (char.IsUpper(c) && sb.Length > 0) sb.Append('_');
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        /// <summary>Menús: cambia la opción seleccionada.</summary>
        public static void MenuMover() => Efecto(Sfx.UiMover);
        /// <summary>Menús: se pulsa una opción.</summary>
        public static void MenuAceptar() => Efecto(Sfx.UiAceptar);
        /// <summary>Menús: se cierra o se cancela.</summary>
        public static void MenuVolver() => Efecto(Sfx.UiVolver);

        private static float ultimoCristalJefe = -1f;

        /// <summary>Habilidad de un jefe (claves Sonido.Sfx.Carcelero…, Caballero…, Inquisidor…, Rey…). Los cristales
        /// de la lluvia caen muy seguidos: como mucho uno cada 0,06 s.</summary>
        public static void Jefe(string clave)
        {
            if (clave == Sfx.ReyCristal)
            {
                if (Time.unscaledTime - ultimoCristalJefe < 0.06f) return;
                ultimoCristalJefe = Time.unscaledTime;
            }
            if (Hay(ColeccionSfx, clave)) Efecto(clave);
        }

        /// <summary>Reproduce un efecto (claves en Sonido.Sfx). Sin archivo no hace nada.</summary>
        public static void Efecto(string clave) => AudioSystem.PlaySFX(ColeccionSfx, clave);

        private static AudioClipDataModel baseDatos;

        /// <summary>¿Hay archivo para esta música?</summary>
        public static bool ExisteMusica(string clave) => Hay(ColeccionMusica, clave);

        /// <summary>El clip de un efecto (para quien necesita su propio AudioSource, p. ej. variar el tono). Null si falta.</summary>
        public static AudioClip ClipSfx(string clave)
        {
            if (baseDatos == null) baseDatos = Resources.Load<AudioClipDataModel>("Audio/AudioDatabase");
            if (baseDatos == null || baseDatos.Collections == null) return null;
            foreach (var c in baseDatos.Collections)
                if (c != null && c.CollectionName == ColeccionSfx && c.Clips != null)
                    foreach (var e in c.Clips)
                        if (e != null && e.Key == clave) return e.Clip;
            return null;
        }

        /// <summary>Volumen de los efectos de las opciones (0-1).</summary>
        public static float VolumenEfectos => AudioSystem.Instance != null ? AudioSystem.Instance.SfxVolume : 1f;

        private static bool Hay(string coleccion, string clave)
        {
            if (baseDatos == null) baseDatos = Resources.Load<AudioClipDataModel>("Audio/AudioDatabase");
            if (baseDatos == null || baseDatos.Collections == null) return false;
            foreach (var c in baseDatos.Collections)
                if (c != null && c.CollectionName == coleccion && c.Clips != null)
                    foreach (var e in c.Clips)
                        if (e != null && e.Key == clave && e.Clip != null) return true;
            return false;
        }
    }
}
