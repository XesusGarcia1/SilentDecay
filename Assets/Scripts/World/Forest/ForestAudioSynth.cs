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
        /// Loop continuo y natural de lluvia cayendo sobre pinos y tierra húmeda (8s sin cortes ni siseo áspero).
        /// Combina cama filtrada suave (sin ruido blanco agresivo) + gotas orgánicas aleatorias sobre hojas.
        /// </summary>
        public static AudioClip CreateContinuousRainLoop()
        {
            int length = SampleRate * 8;
            float[] raw = new float[length];
            System.Random rng = new System.Random(2027);

            // Filtro rosa aproximado + paso-banda suave para lluvia cálida de bosque
            float b0 = 0f, b1 = 0f, b2 = 0f;
            float hpPrev = 0f, hpOut = 0f;
            float lpBed = 0f;

            for (int i = 0; i < length; i++)
            {
                float t = i / (float)length;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                // Ruido rosa ligero (Paul Kellet simplificado) -> mucho más natural que ruido blanco
                b0 = 0.9970f * b0 + white * 0.0290f;
                b1 = 0.9850f * b1 + white * 0.0325f;
                b2 = 0.9500f * b2 + white * 0.0480f;
                float pink = (b0 + b1 + b2 + white * 0.085f);

                // Quitar subgraves fangosos (high-pass suave) y suavizar agudos metálicos (low-pass)
                hpOut = 0.94f * (hpOut + pink - hpPrev);
                hpPrev = pink;
                lpBed = 0.62f * lpBed + 0.38f * hpOut;

                // Respiración sutil de la lluvia entre las copas de los árboles
                float swell = 0.86f + 0.14f * Mathf.Sin(t * Mathf.PI * 2f) + 0.06f * Mathf.Sin(t * Mathf.PI * 4f + 1.3f);
                raw[i] = lpBed * 1.45f * swell;
            }

            // Salpicaduras individuales de gotas cayendo sobre hojas/madera alrededor del jugador
            int dropCount = 260;
            for (int d = 0; d < dropCount; d++)
            {
                int startSample = rng.Next(0, length);
                int dropLen = rng.Next(70, 210);
                float amp = (float)(0.05 + rng.NextDouble() * 0.14);
                float freq = (float)(650.0 + rng.NextDouble() * 1450.0);

                for (int k = 0; k < dropLen; k++)
                {
                    int idx = (startSample + k) % length;
                    float dt = k / (float)dropLen;
                    float env = Mathf.Exp(-dt * 7.5f) * Mathf.Clamp01(dt * 18f);
                    float tick = Mathf.Sin(2f * Mathf.PI * freq * (k / (float)SampleRate)) * 0.55f
                               + ((float)(rng.NextDouble() * 2.0 - 1.0)) * 0.45f;
                    raw[idx] += tick * env * amp;
                }
            }

            // Crossfade exacto en los extremos (0.35s) para loop 100% libre de clic
            int fadeSamples = Mathf.RoundToInt(SampleRate * 0.35f);
            float[] data = new float[length];
            for (int i = 0; i < length; i++)
            {
                data[i] = Mathf.Clamp(raw[i], -0.82f, 0.82f);
            }
            for (int i = 0; i < fadeSamples; i++)
            {
                float k = i / (float)fadeSamples;
                int tailIdx = length - fadeSamples + i;
                float blended = Mathf.Lerp(raw[tailIdx], raw[i], k);
                data[i] = Mathf.Clamp(blended, -0.82f, 0.82f);
            }

            AudioClip clip = AudioClip.Create("Forest_ContinuousRain_Original", length, 1, SampleRate, false);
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

        /// <summary>
        /// Trueno lejano rodando entre las montañas/pinos (4.2s): golpe seco inicial + retumbo subgrave.
        /// </summary>
        public static AudioClip CreateDistantThunder()
        {
            int length = Mathf.RoundToInt(SampleRate * 4.2f);
            float[] data = new float[length];
            System.Random rng = new System.Random(8421);

            float lp1 = 0f, lp2 = 0f, lp3 = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)length;
                float sec = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                // Estallido inicial + retumbo ondulante que se aleja
                float crack = Mathf.Exp(-sec * 4.8f) * 0.85f;
                float rumbleWaves = (0.55f + 0.45f * Mathf.Sin(sec * 3.7f + 0.4f) * Mathf.Sin(sec * 1.9f))
                                    * Mathf.Pow(1f - t, 1.35f) * Mathf.Clamp01(sec * 8f);

                lp1 = 0.96f * lp1 + 0.04f * white;
                lp2 = 0.94f * lp2 + 0.06f * lp1;
                lp3 = 0.88f * lp3 + 0.12f * lp2;

                float subBoom = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(54f, 28f, t) * sec) * Mathf.Exp(-sec * 1.8f) * 0.45f;
                data[i] = Mathf.Clamp((lp2 * 4.2f * rumbleWaves + lp3 * 2.4f * crack + subBoom), -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("Forest_DistantThunder_Original", length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Chasquido seco y repentino de rama rompiéndose justo detrás del jugador (0.38s).
        /// </summary>
        public static AudioClip CreateTwigSnap()
        {
            int length = Mathf.RoundToInt(SampleRate * 0.38f);
            float[] data = new float[length];
            System.Random rng = new System.Random(6209);

            float prev = 0f;
            for (int i = 0; i < length; i++)
            {
                float sec = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hp = white - prev * 0.72f;
                prev = white;

                // Dos micro-quiebres muy seguidos (astilla + fractura)
                float e1 = Mathf.Exp(-sec * 55f);
                float e2 = (sec > 0.055f) ? Mathf.Exp(-(sec - 0.055f) * 32f) * 0.85f : 0f;
                float woodRes = Mathf.Sin(2f * Mathf.PI * 640f * sec) * e1 * 0.35f +
                                Mathf.Sin(2f * Mathf.PI * 410f * sec) * e2 * 0.30f;

                data[i] = Mathf.Clamp((hp * (e1 * 1.35f + e2 * 1.1f) + woodRes) * 0.9f, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("Forest_TwigSnap_Original", length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Tres pisadas lentas sobre hojas secas y ramas (1.75s) — se detienen en seco si volteas.
        /// </summary>
        public static AudioClip CreateLeafFootsteps()
        {
            int length = Mathf.RoundToInt(SampleRate * 1.75f);
            float[] data = new float[length];
            System.Random rng = new System.Random(4913);

            float[] stepTimes = new float[] { 0.08f, 0.62f, 1.18f };
            float lp = 0f, prev = 0f;

            for (int i = 0; i < length; i++)
            {
                float sec = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float crunch = white - prev * 0.65f;
                prev = white;
                lp = 0.82f * lp + 0.18f * white;

                float env = 0f;
                float thud = 0f;
                for (int s = 0; s < stepTimes.Length; s++)
                {
                    float dt = sec - stepTimes[s];
                    if (dt >= 0f && dt < 0.28f)
                    {
                        float e = Mathf.Sin((dt / 0.28f) * Mathf.PI) * Mathf.Exp(-dt * 5.5f);
                        env += e;
                        thud += Mathf.Sin(2f * Mathf.PI * 75f * dt) * Mathf.Exp(-dt * 24f) * 0.45f;
                    }
                }

                data[i] = Mathf.Clamp((crunch * 0.65f + lp * 0.75f) * env + thud, -0.9f, 0.9f);
            }

            AudioClip clip = AudioClip.Create("Forest_LeafFootsteps_Original", length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Alarido distorsionado de madera rasgándose + impacto grave para el Jumpscare de El Velado (1.25s).
        /// </summary>
        public static AudioClip CreateVeladoJumpscareShriek()
        {
            int length = Mathf.RoundToInt(SampleRate * 1.25f);
            float[] data = new float[length];
            System.Random rng = new System.Random(9973);

            float p1 = 0f, p2 = 0f, p3 = 0f;
            float lp = 0f;

            for (int i = 0; i < length; i++)
            {
                float t = i / (float)length;
                float sec = i / (float)SampleRate;
                float env = Mathf.Clamp01(sec * 80f) * Mathf.Pow(1f - t, 0.75f);

                // Tres frecuencias disonantes moduladas agresivamente (alarido orgánico inhumano)
                float vib = Mathf.Sin(sec * 46f) * 38f;
                float f1 = Mathf.Lerp(420f, 195f, t) + vib;
                float f2 = Mathf.Lerp(615f, 290f, t) - vib * 1.3f;
                float f3 = Mathf.Lerp(980f, 520f, t) + Mathf.Sin(sec * 73f) * 65f;

                p1 += (2f * Mathf.PI * f1) / SampleRate;
                p2 += (2f * Mathf.PI * f2) / SampleRate;
                p3 += (2f * Mathf.PI * f3) / SampleRate;

                float scream = (float)System.Math.Tanh((Mathf.Sin(p1) * 0.9f + Mathf.Sin(p2) * 0.75f + Mathf.Sin(p3) * 0.5f) * 2.4f);

                // Impacto subgrave al inicio + estruendo rasgado
                float slam = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(95f, 26f, Mathf.Clamp01(sec * 2.5f)) * sec) * Mathf.Exp(-sec * 3.8f) * 1.1f;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = 0.65f * lp + 0.35f * noise;

                data[i] = Mathf.Clamp((scream * 0.62f + slam * 0.65f + lp * 0.45f) * env, -0.98f, 0.98f);
            }

            AudioClip clip = AudioClip.Create("Velado_JumpscareShriek_Original", length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Pisada orgánica sobre lodo húmedo, charcos y hojas de pino (0.22–0.26s) exclusiva para el Bosque.
        /// </summary>
        public static AudioClip CreateForestMudStep(bool isRun)
        {
            float duration = isRun ? 0.21f : 0.26f;
            int length = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[length];
            System.Random rng = new System.Random(isRun ? 8821 : 4419);

            float lpMud = 0f, lpSquelch = 0f, prev = 0f;
            float gain = isRun ? 0.88f : 0.62f;

            for (int i = 0; i < length; i++)
            {
                float t = i / (float)length;
                float sec = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                // 1. Golpe sordo del talón sobre tierra mojada
                float thudEnv = Mathf.Exp(-sec * (isRun ? 28f : 22f));
                float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(92f, 44f, t) * sec) * thudEnv * 0.52f;

                // 2. Chof húmedo de barro (band-pass medio-grave)
                lpMud = 0.86f * lpMud + 0.14f * white;
                float mudEnv = Mathf.Sin(t * Mathf.PI) * Mathf.Exp(-t * 2.4f);
                float mudSquelch = lpMud * mudEnv * 1.45f;

                // 3. Crujido breve de agujas de pino / gravilla mojada al apoyar la punta
                float hp = white - prev * 0.78f;
                prev = white;
                lpSquelch = 0.68f * lpSquelch + 0.32f * hp;
                float leafEnv = Mathf.Clamp01((t - 0.14f) * 8f) * Mathf.Exp(-Mathf.Max(0f, t - 0.14f) * 6.5f);
                float wetLeaves = lpSquelch * leafEnv * (isRun ? 0.65f : 0.48f);

                data[i] = Mathf.Clamp((thud + mudSquelch + wetLeaves) * gain, -0.92f, 0.92f);
            }

            AudioClip clip = AudioClip.Create(isRun ? "Forest_MudRunStep" : "Forest_MudWalkStep", length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
