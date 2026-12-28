using UnityEngine;

namespace SilentDecay.Forest
{
    /// <summary>
    /// Sintetizador de audio 100% original y exclusivo para el Capítulo 4 (Bosque y El Velado).
    /// Evita reciclar sonidos de Túneles u Hospital y mantiene el peso del APK en 0 KB extra.
    /// Si el desarrollador asigna clips .ogg/.mp3 propios en el Inspector, esos siempre tienen prioridad.
    /// </summary>
    public static class ForestAudioSynth
    {
        private const int SampleRate = 22050;

        /// <summary>
        /// Ambiente nocturno del bosque (loop de 12s): brisa entre pinos, ráfagas lentas y fondo frío de niebla.
        /// </summary>
        public static AudioClip CreateForestNightAmbience()
        {
            int length = SampleRate * 12;
            float[] data = new float[length];
            System.Random rng = new System.Random(4041);

            float lp1 = 0f, lp2 = 0f, lp3 = 0f;
            float leafPrev = 0f;

            for (int i = 0; i < length; i++)
            {
                float t = i / (float)length; // 0..1 cíclico exacto
                float sec = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                // Capa 1: Viento grave profundo moviéndose entre troncos
                lp1 = 0.985f * lp1 + 0.015f * white;
                lp2 = 0.965f * lp2 + 0.035f * lp1;
                float slowGust = 0.45f + 0.35f * Mathf.Sin(t * Mathf.PI * 2f) + 0.20f * Mathf.Sin(t * Mathf.PI * 6f + 1.1f);
                float deepWind = lp2 * 5.2f * slowGust;

                // Capa 2: Susurro agudo suave de agujas de pino (band-pass ligero)
                float bp = white - leafPrev * 0.82f;
                leafPrev = white;
                lp3 = 0.88f * lp3 + 0.12f * bp;
                float rustleEnv = 0.25f + 0.75f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 4f + 0.6f), 2f);
                float pineNeedles = lp3 * 0.36f * rustleEnv;

                // Capa 3: Resonancia nocturna muy tenue (tensión liminal sin parecer túnel)
                float eerieBed = (Mathf.Sin(2f * Mathf.PI * 52f * sec) * 0.55f +
                                  Mathf.Sin(2f * Mathf.PI * 78.5f * sec) * 0.35f) *
                                 (0.035f + 0.02f * Mathf.Sin(t * Mathf.PI * 2f));

                data[i] = Mathf.Clamp(deepWind + pineNeedles + eerieBed, -0.85f, 0.85f);
            }

            AudioClip clip = AudioClip.Create("Forest_NightAmbience_Original", length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Crujido orgánico de madera/raíces tensándose o rama rompiéndose (3 variantes por semilla).
        /// </summary>
        public static AudioClip CreateWoodCreak(int variantSeed)
        {
            float duration = 0.95f + (variantSeed % 3) * 0.25f;
            int length = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[length];
            System.Random rng = new System.Random(7100 + variantSeed * 97);

            float baseFreq = 95f + (variantSeed % 3) * 28f;
            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < length; i++)
            {
                float t = i / (float)length;
                float env = Mathf.Sin(t * Mathf.PI); // Entrada y salida limpia

                // Serie de micro-crujidos (stick-slip de madera retorciéndose)
                float pulseRate = Mathf.Lerp(14f, 5f, t);
                float creakPulse = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * pulseRate * Mathf.PI * 2f)), 3f);

                float instFreq = baseFreq * (1f + 0.35f * Mathf.Sin(t * 9f));
                phase += (2f * Mathf.PI * instFreq) / SampleRate;
                float woodTone = Mathf.Sin(phase) * 0.65f + Mathf.Sin(phase * 2.43f) * 0.35f;

                // Chispazo seco de astilla al romperse
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = 0.78f * lp + 0.22f * noise;
                float snap = (t > 0.35f && t < 0.42f) ? lp * 1.4f : lp * 0.25f;

                data[i] = Mathf.Clamp((woodTone * creakPulse * 0.75f + snap) * env, -0.9f, 0.9f);
            }

            AudioClip clip = AudioClip.Create($"Forest_WoodCreak_{variantSeed}", length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Sonido de despertar / transformación de El Velado (madera rasgándose + caída subgrave).
        /// </summary>
        public static AudioClip CreateVeladoTransform()
        {
            int length = Mathf.RoundToInt(SampleRate * 1.55f);
            float[] data = new float[length];
            System.Random rng = new System.Random(9012);

            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < length; i++)
            {
                float t = i / (float)length;
                float env = Mathf.Pow(1f - t, 1.4f) * Mathf.Clamp01(t * 24f);

                // Subgrave descendente (110 Hz -> 34 Hz)
                float subFreq = Mathf.Lerp(110f, 34f, Mathf.Pow(t, 0.65f));
                phase += (2f * Mathf.PI * subFreq) / SampleRate;
                float sub = Mathf.Sin(phase) * 0.72f;

                // Desgarro seco de corteza
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = 0.82f * lp + 0.18f * noise;
                float crackle = lp * (0.65f + 0.6f * Mathf.Sin(t * 48f));

                data[i] = Mathf.Clamp((sub + crackle * 0.65f) * env, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("Velado_Transform_Original", length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Susurro hueco de viento/bosque cuando El Velado entra en acecho entre la niebla.
        /// </summary>
        public static AudioClip CreateVeladoStalkWhisper()
        {
            int length = Mathf.RoundToInt(SampleRate * 2.4f);
            float[] data = new float[length];
            System.Random rng = new System.Random(3344);

            float lp = 0f, prev = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)length;
                float sec = i / (float)SampleRate;
                float env = Mathf.Sin(t * Mathf.PI);

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hp = white - prev * 0.9f;
                prev = white;
                lp = 0.86f * lp + 0.14f * hp;

                // Resonancia fantasmal que sube y baja lentamente
                float breath = Mathf.Sin(2f * Mathf.PI * 240f * sec) * 0.18f +
                               Mathf.Sin(2f * Mathf.PI * 362f * sec) * 0.10f;
                float mod = 0.55f + 0.45f * Mathf.Sin(t * Mathf.PI * 5f);

                data[i] = Mathf.Clamp((lp * 1.45f + breath) * mod * env * 0.75f, -0.85f, 0.85f);
            }

            AudioClip clip = AudioClip.Create("Velado_StalkWhisper_Original", length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Loop de persecución exclusivo del Bosque: pulso grave tenso + rasgueo acelerado de ramas.
        /// </summary>
        public static AudioClip CreateVeladoHuntLoop()
        {
            int length = SampleRate * 4; // Loop exacto de 4s
            float[] data = new float[length];
            System.Random rng = new System.Random(6619);

            float lp = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)length;
                float sec = i / (float)SampleRate;

                // Latido/golpe grave rítmico (2 golpes por segundo)
                float beatPhase = (sec * 2.0f) % 1.0f;
                float beatEnv = Mathf.Exp(-beatPhase * 8.5f);
                float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(68f, 36f, beatPhase) * beatPhase) * beatEnv * 0.78f;

                // Tensión disonante de cuerdas/viento rasgado
                float tension = (Mathf.Sin(2f * Mathf.PI * 110f * sec) * 0.35f +
                                 Mathf.Sin(2f * Mathf.PI * 116.5f * sec) * 0.35f) *
                                (0.25f + 0.12f * Mathf.Sin(t * Mathf.PI * 4f));

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = 0.88f * lp + 0.12f * white;
                float scrape = lp * beatEnv * 0.45f;

                data[i] = Mathf.Clamp(thump + tension + scrape, -0.92f, 0.92f);
            }

            AudioClip clip = AudioClip.Create("Velado_HuntLoop_Original", length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Sonido breve de transición liminal al avanzar de cruce en la niebla.
        /// </summary>
        public static AudioClip CreateLoopShiftWhoosh()
        {
            int length = Mathf.RoundToInt(SampleRate * 0.75f);
            float[] data = new float[length];
            System.Random rng = new System.Random(5150);

            float lp = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)length;
                float env = Mathf.Sin(t * Mathf.PI);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float cut = Mathf.Lerp(0.03f, 0.16f, env);
                lp = (1f - cut) * lp + cut * white;
                data[i] = Mathf.Clamp(lp * 2.8f * env, -0.75f, 0.75f);
            }

            AudioClip clip = AudioClip.Create("Forest_LoopShift_Original", length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
