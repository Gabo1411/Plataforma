using System;

/// <summary>
/// Sintetizador de efectos de sonido. Genera cada sonido del juego con matemáticas (ondas, ruido y filtros),
/// así el proyecto no necesita archivos de audio. Solo usa System: no depende de Unity.
/// Cada método devuelve muestras mono a 44100 Hz, normalizadas a un pico de 0.9.
/// Para usar un sonido propio basta con poner un clip en Resources/Audio con el nombre del efecto
/// (ver GameAudio): tiene prioridad sobre el sintetizado.
/// </summary>
public static class SfxSynth
{
    public const int SampleRate = 44100;
    private const float TwoPi = MathF.PI * 2f;

    // Notas (Hz)
    private const float C5 = 523.25f, D5 = 587.33f, E5 = 659.25f, G5 = 783.99f, A5 = 880f, C6 = 1046.5f;

    // ============================================================
    // MOVIMIENTO
    // ============================================================

    /// <summary>Pisada sobre tierra/piedra. Cada semilla da una variante distinta.</summary>
    public static float[] Footstep(int seed)
    {
        var r = new Random(seed);
        float[] d = Buffer(0.18f);
        float f0 = 62f + (float)r.NextDouble() * 22f;
        float lowpass = LowPassCoef(700f + (float)r.NextDouble() * 700f);
        float lp = 0f, phase = 0f;

        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)SampleRate;
            phase += TwoPi * f0 * (1f + 1.6f * MathF.Exp(-t * 60f)) / SampleRate;
            float thud = MathF.Sin(phase) * MathF.Exp(-t * 32f);

            lp += lowpass * (Noise(r) - lp);
            float scuff = lp * MathF.Exp(-t * 42f);

            d[i] = (thud * 0.9f + scuff * 2.2f) * Attack(t, 0.0007f);
        }
        return Finish(d);
    }

    /// <summary>Salto: un "fiu" corto que sube de tono.</summary>
    public static float[] Jump()
    {
        const float dur = 0.24f;
        var r = new Random(11);
        float[] d = Buffer(dur);
        float phase = 0f, lp = 0f, lpCoef = LowPassCoef(2500f);

        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)SampleRate;
            float p = t / dur;
            phase += TwoPi * 260f * MathF.Pow(2.4f, p) / SampleRate;

            float n = Noise(r);
            lp += lpCoef * (n - lp);
            float air = n - lp; // ruido agudo

            float env = MathF.Pow(MathF.Sin(MathF.PI * MathF.Min(1f, p)), 0.7f);
            d[i] = (MathF.Sin(phase) * 0.6f + MathF.Sin(phase * 2f) * 0.12f + air * 0.12f) * env;
        }
        return Finish(d);
    }

    /// <summary>Aterrizaje: golpe sordo. El volumen con el que se reproduce depende de la caída.</summary>
    public static float[] Land()
    {
        var r = new Random(23);
        float[] d = Buffer(0.38f);
        float phase = 0f, lp = 0f, lpCoef = LowPassCoef(1000f), lpHi = 0f, lpHiCoef = LowPassCoef(3500f);

        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)SampleRate;
            phase += TwoPi * (45f + 95f * MathF.Exp(-t * 25f)) / SampleRate;
            float thud = MathF.Sin(phase) * MathF.Exp(-t * 14f);

            float n = Noise(r);
            lp += lpCoef * (n - lp);
            lpHi += lpHiCoef * (n - lpHi);
            float body = lp * MathF.Exp(-t * 20f) * 1.3f;
            float grit = (n - lpHi) * MathF.Exp(-t * 70f) * 0.3f;

            d[i] = (thud + body + grit) * Attack(t, 0.0007f);
        }
        return Finish(d);
    }

    /// <summary>Dash: ráfaga de aire que se vuelve grave, con un golpe sordo al empezar.</summary>
    public static float[] Dash()
    {
        const float dur = 0.34f;
        var r = new Random(37);
        float[] d = Buffer(dur);
        float low = 0f, band = 0f, thumpPhase = 0f;

        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)SampleRate;
            float p = t / dur;

            // Filtro paso banda cuyo centro baja de 4000 a 1200 Hz
            float fc = 4000f * MathF.Pow(0.3f, p);
            float f = 2f * MathF.Sin(MathF.PI * fc / SampleRate);
            float high = Noise(r) - low - 0.35f * band;
            band += f * high;
            low += f * band;

            float env = (1f - MathF.Exp(-t * 150f)) * MathF.Exp(-t * 9f);

            thumpPhase += TwoPi * (60f + 70f * MathF.Exp(-t * 30f)) / SampleRate;
            float thump = MathF.Sin(thumpPhase) * MathF.Exp(-t * 28f) * 0.5f;

            d[i] = band * env * 1.6f + thump;
        }
        return Finish(d);
    }

    /// <summary>
    /// Cambio de gravedad. toInverted = true: barrido que sube con un destello al final (el mundo "se da la vuelta");
    /// false: barrido que baja y termina en un golpe grave (vuelve a la normalidad).
    /// </summary>
    public static float[] GravityFlip(bool toInverted)
    {
        const float dur = 0.6f;
        var r = new Random(toInverted ? 51 : 52);
        float[] d = Buffer(dur);
        float phase = 0f, low = 0f, band = 0f;

        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)SampleRate;
            float p = t / dur;
            float freq = toInverted ? 140f * MathF.Pow(6.5f, p) : 900f * MathF.Pow(0.16f, p);
            phase += TwoPi * freq / SampleRate;

            // Ruido filtrado que acompaña el barrido
            float fc = MathF.Min(freq * 1.5f, 6000f);
            float f = 2f * MathF.Sin(MathF.PI * fc / SampleRate);
            float high = Noise(r) - low - 0.3f * band;
            band += f * high;
            low += f * band;

            float env = MathF.Sin(MathF.PI * MathF.Min(1f, p));
            float tremolo = 0.8f + 0.2f * MathF.Sin(TwoPi * 22f * t);
            d[i] = (MathF.Sin(phase) * 0.5f + MathF.Sin(phase * 1.5f) * 0.2f + band * 0.9f) * env * tremolo;
        }

        if (toInverted)
        {
            Ping(d, 0.38f, 1318.5f, 0.35f, 9f);
            Ping(d, 0.43f, 1975.5f, 0.2f, 11f);
        }
        else
        {
            Thump(d, 0.4f, 70f, 0.8f);
        }
        return Finish(d);
    }

    // ============================================================
    // OBJETOS Y SUCESOS
    // ============================================================

    /// <summary>Moneda: dos notas rápidas, la segunda más aguda.</summary>
    public static float[] Coin()
    {
        float[] d = Buffer(0.6f);
        Ping(d, 0f, 987.77f, 0.8f, 16f);
        Ping(d, 0.075f, 1318.5f, 1f, 7f);
        return Finish(d);
    }

    /// <summary>
    /// Se encienden las runas del monolito: un zumbido grave que crece y seis campanillas ascendentes,
    /// una cada 0.25 s (igual que el encendido de las runas).
    /// </summary>
    public static float[] MonolithAwaken()
    {
        float[] d = Buffer(3.6f);

        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)SampleRate;
            float swell = Smooth(0f, 1.4f, t) * (1f - Smooth(2.4f, 3.6f, t));
            float hum = MathF.Sin(TwoPi * 65.41f * t) * 0.5f
                      + MathF.Sin(TwoPi * 98f * t) * 0.35f
                      + MathF.Sin(TwoPi * 130.8f * t) * 0.2f;
            d[i] += hum * swell * (0.85f + 0.15f * MathF.Sin(TwoPi * 3f * t)) * 0.55f;
        }

        float[] notes = { C5, D5, E5, G5, A5, C6 };
        for (int i = 0; i < notes.Length; i++)
            Chime(d, 0.05f + i * 0.25f, notes[i], 0.5f, 2.2f);

        return Finish(d);
    }

    /// <summary>El monolito concede el poder: golpe grave profundo y campanas que se abren.</summary>
    public static float[] PowerUnlock()
    {
        var r = new Random(71);
        float[] d = Buffer(2.8f);
        float phase = 0f, lp = 0f, lpCoef = LowPassCoef(400f);

        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)SampleRate;
            phase += TwoPi * (38f + 70f * MathF.Exp(-t * 3.5f)) / SampleRate;
            lp += lpCoef * (Noise(r) - lp);
            float shimmer = MathF.Sin(TwoPi * 1568f * t) * Smooth(0.2f, 0.8f, t) * MathF.Exp(-t * 1.6f) * 0.08f;
            d[i] = MathF.Sin(phase) * MathF.Exp(-t * 2.2f) * 0.9f + lp * MathF.Exp(-t * 6f) * 0.6f + shimmer;
        }

        float[] notes = { 392f, 587.33f, 783.99f, 1174.7f };
        for (int i = 0; i < notes.Length; i++)
            Chime(d, 0.1f + i * 0.14f, notes[i], 0.45f, 1.6f);

        return Finish(d);
    }

    /// <summary>Nivel completado: arpegio ascendente y acorde mayor sostenido con destellos.</summary>
    public static float[] LevelComplete()
    {
        float[] d = Buffer(4.2f);

        float[] arpeggio = { C5, E5, G5, C6 };
        for (int i = 0; i < arpeggio.Length; i++)
            Voice(d, i * 0.16f, arpeggio[i], 0.5f, 5f);

        float[] chord = { C5, E5, G5, C6, 1567.98f };
        for (int i = 0; i < chord.Length; i++)
            Voice(d, 0.72f, chord[i], i == 4 ? 0.25f : 0.4f, 1.1f);

        Chime(d, 0.78f, 2093f, 0.3f, 2.4f);
        Chime(d, 0.95f, 1567.98f, 0.3f, 2.4f);
        Chime(d, 1.12f, 2637f, 0.25f, 2.4f);
        Chime(d, 1.3f, 2093f, 0.2f, 2.4f);

        return Finish(d);
    }

    // ============================================================
    // PIEZAS BÁSICAS
    // ============================================================

    /// <summary>Nota limpia con armónicos (tipo moneda / ping).</summary>
    private static void Ping(float[] buf, float start, float freq, float amp, float decay)
    {
        int first = (int)(start * SampleRate);
        for (int i = first; i < buf.Length; i++)
        {
            float t = (i - first) / (float)SampleRate;
            float env = Attack(t, 0.002f) * MathF.Exp(-t * decay);
            if (env < 0.0005f && t > 0.05f) break;
            float s = MathF.Sin(TwoPi * freq * t)
                    + 0.4f * MathF.Sin(TwoPi * freq * 2f * t) * MathF.Exp(-t * decay)
                    + 0.15f * MathF.Sin(TwoPi * freq * 3f * t) * MathF.Exp(-t * decay * 2f);
            buf[i] += s * env * amp * 0.6f;
        }
    }

    /// <summary>Campanilla de cristal: parciales no armónicos, con la cola larga.</summary>
    private static void Chime(float[] buf, float start, float freq, float amp, float decay)
    {
        int first = (int)(start * SampleRate);
        for (int i = first; i < buf.Length; i++)
        {
            float t = (i - first) / (float)SampleRate;
            float env = Attack(t, 0.003f) * MathF.Exp(-t * decay);
            if (env < 0.0003f && t > 0.05f) break;
            float s = MathF.Sin(TwoPi * freq * t)
                    + 0.35f * MathF.Sin(TwoPi * freq * 2.76f * t) * MathF.Exp(-t * decay * 1.5f)
                    + 0.15f * MathF.Sin(TwoPi * freq * 5.4f * t) * MathF.Exp(-t * decay * 2.5f);
            buf[i] += s * env * amp * 0.6f;
        }
    }

    /// <summary>Nota de sintetizador suave (varios armónicos y dos osciladores ligeramente desafinados).</summary>
    private static void Voice(float[] buf, float start, float freq, float amp, float decay)
    {
        int first = (int)(start * SampleRate);
        float[] harmonics = { 1f, 0.6f, 0.4f, 0.25f, 0.12f };
        for (int i = first; i < buf.Length; i++)
        {
            float t = (i - first) / (float)SampleRate;
            float env = Attack(t, 0.02f) * MathF.Exp(-t * decay);
            if (env < 0.0003f && t > 0.1f) break;

            float s = 0f;
            for (int h = 0; h < harmonics.Length; h++)
            {
                float f = freq * (h + 1);
                if (f > 9000f) break;
                s += harmonics[h] * (MathF.Sin(TwoPi * f * t) + MathF.Sin(TwoPi * f * 1.004f * t)) * 0.5f;
            }
            buf[i] += s * env * amp * 0.35f;
        }
    }

    /// <summary>Golpe grave que cae de tono.</summary>
    private static void Thump(float[] buf, float start, float freq, float amp)
    {
        int first = (int)(start * SampleRate);
        float phase = 0f;
        for (int i = first; i < buf.Length; i++)
        {
            float t = (i - first) / (float)SampleRate;
            phase += TwoPi * freq * (1f + 0.8f * MathF.Exp(-t * 30f)) / SampleRate;
            buf[i] += MathF.Sin(phase) * MathF.Exp(-t * 22f) * Attack(t, 0.002f) * amp;
        }
    }

    // ============================================================
    // UTILIDADES
    // ============================================================

    private static float[] Buffer(float seconds)
    {
        return new float[(int)MathF.Ceiling(seconds * SampleRate)];
    }

    private static float Noise(Random r)
    {
        return (float)(r.NextDouble() * 2.0 - 1.0);
    }

    /// <summary>Coeficiente de un filtro paso bajo de un polo.</summary>
    private static float LowPassCoef(float cutoff)
    {
        return 1f - MathF.Exp(-TwoPi * cutoff / SampleRate);
    }

    /// <summary>Subida rápida de 0 a 1 para evitar chasquidos al empezar.</summary>
    private static float Attack(float t, float time)
    {
        return t >= time ? 1f : t / time;
    }

    private static float Smooth(float a, float b, float x)
    {
        float t = MathF.Max(0f, MathF.Min(1f, (x - a) / (b - a)));
        return t * t * (3f - 2f * t);
    }

    /// <summary>Normaliza al pico indicado y apaga el final para que no haya chasquidos.</summary>
    private static float[] Finish(float[] d, float peak = 0.9f)
    {
        float max = 0f;
        for (int i = 0; i < d.Length; i++) max = MathF.Max(max, MathF.Abs(d[i]));
        float gain = max > 0.0001f ? peak / max : 1f;

        int fade = Math.Min(d.Length, (int)(0.01f * SampleRate));
        for (int i = 0; i < d.Length; i++)
        {
            d[i] *= gain;
            int fromEnd = d.Length - 1 - i;
            if (fromEnd < fade) d[i] *= fromEnd / (float)fade;
        }
        return d;
    }
}
