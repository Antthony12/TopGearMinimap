using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using GTA;
using GTA.UI;

/// <summary>
/// v1.0.0 - Muestra un pequeño mapa superpuesto de Top Gear UK Test Track con un marcador
/// en vivo (pin.png) que rastrea la posición del jugador. El mapa solo aparece
/// mientras el jugador esté cerca del circuito real, usando puntos de telemetría
/// reales (incrustados más abajo) como línea de referencia. La posición/tamaño
/// del mapa y el radio de deteccion se configuran mediante TopGearMinimap.ini.
/// </summary>
public class TopGearMinimap : Script
{
    private CustomSprite mapSprite;
    private CustomSprite pinSprite;
    private bool enabled = true;

    // Posición y tamaño en pantalla de la superposición del mapa, cargados desde TopGearMinimap.ini
    // (usa estos valores por defecto si el archivo o un valor falta/es inválido).
    private PointF mapScreenPos = new PointF(-80, 0);
    private SizeF mapScreenSize = new SizeF(400, 400);
    private SizeF pinSize = new SizeF(6, 6);

    // Si el mod del circuito se mueve de sitio en el mundo de GTA (traslacion pura,
    // sin rotar), pon aqui cuanto se ha desplazado y el mapa lo compensa solo.
    // No sirve si ademas rotaron el circuito: en ese caso hay que regrabar la vuelta.
    private float worldOffsetX = 0f;
    private float worldOffsetY = 0f;

    // Qué tan cerca (en unidades del juego, aproximadamente metros) necesita estar el jugador
    // de la línea grabada para considerarse "en el circuito". Configurable via .ini.
    private float ON_TRACK_DISTANCE = 20.0f;

    private const float CANVAS = 972.0f;

    // --- Transformación mundo -> píxel del lienzo topgear.png (972x972) ---
    // Derivada del bounding box de una vuelta grabada real.
    private const float MIN_X = 11318.9600000f;
    private const float MIN_Y = -11980.8800000f;
    private const float SCALE = 0.8686422109f;
    private const float OFF_X = 40.0000000f;
    private const float OFF_Y = 370.3793785f;

    // Telemetría real de una vuelta grabada (~309 puntos, uno cada ~9m), usada
    // solo para detectar si el jugador está cerca del circuito. Incrustada
    // directamente aquí para no necesitar ningún archivo de datos aparte.
    private static readonly float[] TRACK_X = {
            12285.85f, 12276.47f, 12267.24f, 12258.12f, 12248.60f, 12239.62f, 12230.46f, 12221.17f, 12212.18f, 12202.89f,
            12193.32f, 12184.20f, 12174.97f, 12165.69f, 12156.33f, 12146.89f, 12137.32f, 12128.30f, 12119.29f, 12110.21f,
            12101.10f, 12091.93f, 12082.73f, 12073.50f, 12064.24f, 12054.98f, 12045.72f, 12036.42f, 12027.25f, 12018.32f,
            12009.62f, 12000.37f, 11991.11f, 11982.56f, 11974.05f, 11965.47f, 11956.86f, 11948.33f, 11939.88f, 11931.65f,
            11922.93f, 11914.32f, 11905.82f, 11897.39f, 11888.46f, 11879.68f, 11871.04f, 11861.92f, 11852.88f, 11843.95f,
            11834.65f, 11825.62f, 11816.34f, 11807.28f, 11798.35f, 11789.34f, 11780.27f, 11771.27f, 11762.56f, 11753.75f,
            11745.02f, 11736.87f, 11730.61f, 11727.03f, 11725.76f, 11725.81f, 11727.80f, 11730.93f, 11734.91f, 11740.09f,
            11745.58f, 11751.28f, 11757.40f, 11763.79f, 11770.19f, 11776.38f, 11782.79f, 11788.92f, 11795.00f, 11801.13f,
            11807.24f, 11814.68f, 11822.98f, 11831.44f, 11839.99f, 11848.77f, 11857.54f, 11866.48f, 11874.92f, 11882.72f,
            11889.98f, 11896.55f, 11901.70f, 11904.55f, 11904.77f, 11902.89f, 11898.30f, 11891.62f, 11883.31f, 11874.49f,
            11865.22f, 11856.05f, 11847.09f, 11838.03f, 11829.04f, 11820.07f, 11810.98f, 11801.91f, 11793.09f, 11784.04f,
            11775.31f, 11766.38f, 11757.20f, 11748.35f, 11739.31f, 11730.21f, 11720.89f, 11711.95f, 11702.68f, 11693.18f,
            11684.17f, 11675.02f, 11665.71f, 11656.34f, 11646.88f, 11637.33f, 11627.64f, 11618.63f, 11609.55f, 11600.36f,
            11591.06f, 11581.66f, 11572.21f, 11562.78f, 11553.20f, 11543.51f, 11534.51f, 11525.47f, 11515.89f, 11506.46f,
            11497.22f, 11488.14f, 11478.51f, 11469.08f, 11459.82f, 11450.79f, 11441.38f, 11432.18f, 11422.91f, 11413.73f,
            11404.46f, 11395.37f, 11386.36f, 11377.42f, 11370.16f, 11364.16f, 11358.05f, 11350.22f, 11341.36f, 11333.74f,
            11327.34f, 11322.80f, 11319.91f, 11318.96f, 11319.64f, 11321.52f, 11324.43f, 11328.63f, 11334.14f, 11340.83f,
            11348.21f, 11356.32f, 11364.77f, 11373.39f, 11382.03f, 11390.44f, 11399.03f, 11407.97f, 11416.61f, 11425.42f,
            11434.44f, 11443.14f, 11452.02f, 11461.04f, 11469.62f, 11478.21f, 11486.89f, 11495.77f, 11504.79f, 11513.78f,
            11522.80f, 11531.87f, 11541.00f, 11549.56f, 11558.15f, 11566.84f, 11575.55f, 11584.31f, 11593.13f, 11602.09f,
            11611.06f, 11620.07f, 11629.06f, 11637.86f, 11646.44f, 11655.05f, 11663.96f, 11672.73f, 11681.93f, 11691.09f,
            11700.37f, 11709.65f, 11718.91f, 11727.61f, 11736.34f, 11744.52f, 11752.48f, 11760.05f, 11767.44f, 11774.42f,
            11781.42f, 11788.25f, 11794.87f, 11801.39f, 11807.99f, 11814.17f, 11820.33f, 11826.50f, 11832.67f, 11838.89f,
            11845.17f, 11851.47f, 11857.79f, 11864.13f, 11870.41f, 11876.57f, 11882.78f, 11889.11f, 11895.63f, 11902.50f,
            11909.86f, 11917.68f, 11925.34f, 11933.36f, 11941.66f, 11950.13f, 11958.70f, 11967.36f, 11976.09f, 11985.02f,
            11994.09f, 12003.25f, 12012.50f, 12021.82f, 12031.17f, 12040.61f, 12050.10f, 12059.67f, 12069.36f, 12079.11f,
            12088.20f, 12097.43f, 12106.75f, 12116.04f, 12125.38f, 12134.67f, 12144.02f, 12153.33f, 12162.67f, 12172.01f,
            12181.42f, 12190.71f, 12200.02f, 12209.32f, 12218.59f, 12227.84f, 12236.95f, 12246.53f, 12256.07f, 12264.97f,
            12274.25f, 12283.32f, 12292.06f, 12300.78f, 12309.58f, 12317.74f, 12325.28f, 12331.88f, 12337.04f, 12340.79f,
            12342.77f, 12343.21f, 12343.22f, 12343.33f, 12343.88f, 12344.65f, 12345.21f, 12345.45f, 12345.57f, 12345.82f,
            12345.85f, 12342.72f, 12336.38f, 12327.88f, 12318.66f, 12309.33f, 12300.28f, 12290.96f, 12285.85f,
    };

    private static readonly float[] TRACK_Y = {
            -11803.43f, -11802.97f, -11802.49f, -11801.96f, -11801.33f, -11800.58f, -11799.73f, -11799.00f, -11798.48f, -11798.11f,
            -11797.89f, -11797.68f, -11797.29f, -11796.75f, -11796.17f, -11795.57f, -11794.95f, -11794.38f, -11793.81f, -11793.25f,
            -11792.69f, -11792.11f, -11791.41f, -11790.49f, -11789.28f, -11787.80f, -11786.10f, -11784.17f, -11781.87f, -11779.28f,
            -11776.67f, -11773.90f, -11771.09f, -11768.21f, -11765.03f, -11761.67f, -11758.23f, -11754.55f, -11750.63f, -11746.68f,
            -11742.49f, -11738.52f, -11734.83f, -11731.52f, -11728.33f, -11725.31f, -11722.38f, -11719.65f, -11717.64f, -11716.22f,
            -11715.08f, -11714.67f, -11715.00f, -11716.16f, -11717.95f, -11720.01f, -11722.43f, -11725.15f, -11728.07f, -11731.20f,
            -11734.43f, -11738.94f, -11745.50f, -11753.75f, -11762.80f, -11771.92f, -11780.96f, -11789.75f, -11797.87f, -11805.65f,
            -11812.82f, -11819.81f, -11826.96f, -11833.73f, -11840.38f, -11846.96f, -11853.85f, -11860.60f, -11867.51f, -11874.56f,
            -11881.17f, -11886.81f, -11890.90f, -11894.40f, -11897.54f, -11900.33f, -11903.13f, -11906.09f, -11909.25f, -11913.74f,
            -11919.50f, -11926.05f, -11933.47f, -11942.13f, -11951.26f, -11960.35f, -11968.43f, -11974.60f, -11978.54f, -11980.64f,
            -11980.88f, -11980.10f, -11978.95f, -11977.46f, -11975.86f, -11974.19f, -11972.33f, -11970.24f, -11967.99f, -11965.60f,
            -11963.29f, -11960.92f, -11958.49f, -11956.18f, -11954.08f, -11952.32f, -11950.81f, -11949.55f, -11948.32f, -11947.00f,
            -11945.80f, -11944.95f, -11944.50f, -11944.28f, -11944.15f, -11944.03f, -11943.89f, -11943.77f, -11943.64f, -11943.51f,
            -11943.34f, -11943.11f, -11942.94f, -11942.84f, -11942.81f, -11942.89f, -11943.06f, -11943.23f, -11943.14f, -11942.84f,
            -11942.65f, -11942.64f, -11942.70f, -11942.77f, -11942.82f, -11942.80f, -11942.64f, -11942.40f, -11942.12f, -11941.84f,
            -11941.56f, -11941.29f, -11941.47f, -11943.56f, -11948.80f, -11955.56f, -11962.34f, -11966.62f, -11966.04f, -11961.25f,
            -11954.91f, -11946.94f, -11938.43f, -11929.43f, -11920.16f, -11911.06f, -11902.40f, -11894.05f, -11886.84f, -11880.26f,
            -11874.51f, -11869.88f, -11866.00f, -11862.59f, -11859.35f, -11856.12f, -11852.79f, -11849.41f, -11846.35f, -11843.38f,
            -11840.37f, -11837.51f, -11834.65f, -11831.74f, -11828.96f, -11826.14f, -11823.26f, -11820.32f, -11817.33f, -11814.26f,
            -11811.09f, -11807.86f, -11804.60f, -11801.55f, -11798.48f, -11795.36f, -11792.25f, -11789.13f, -11786.00f, -11782.96f,
            -11780.18f, -11777.49f, -11774.64f, -11771.65f, -11768.54f, -11765.29f, -11762.27f, -11760.18f, -11758.84f, -11758.14f,
            -11758.48f, -11759.84f, -11762.18f, -11765.12f, -11768.57f, -11772.50f, -11777.25f, -11782.84f, -11788.92f, -11794.79f,
            -11800.86f, -11807.39f, -11814.26f, -11821.21f, -11828.27f, -11834.91f, -11841.56f, -11848.26f, -11855.03f, -11861.84f,
            -11868.71f, -11875.59f, -11882.47f, -11889.40f, -11896.43f, -11903.52f, -11910.72f, -11917.90f, -11924.94f, -11931.74f,
            -11938.05f, -11943.77f, -11948.50f, -11952.64f, -11956.20f, -11959.33f, -11962.30f, -11965.23f, -11967.89f, -11970.02f,
            -11971.63f, -11972.94f, -11974.03f, -11974.87f, -11975.42f, -11975.78f, -11976.10f, -11976.28f, -11976.24f, -11976.17f,
            -11976.19f, -11976.21f, -11976.17f, -11976.08f, -11975.98f, -11975.88f, -11975.79f, -11975.71f, -11975.63f, -11975.57f,
            -11975.50f, -11975.45f, -11975.38f, -11975.26f, -11974.98f, -11974.46f, -11973.73f, -11972.77f, -11971.62f, -11970.22f,
            -11968.40f, -11966.33f, -11964.13f, -11961.51f, -11958.06f, -11953.82f, -11948.45f, -11941.79f, -11933.98f, -11925.35f,
            -11916.30f, -11906.90f, -11897.68f, -11888.60f, -11879.21f, -11869.78f, -11860.58f, -11851.30f, -11842.15f, -11833.14f,
            -11824.01f, -11815.62f, -11809.12f, -11805.71f, -11804.64f, -11804.10f, -11803.49f, -11803.29f, -11803.43f,
    };

    private readonly string scriptDir;
    private readonly Dictionary<string, Dictionary<string, string>> ini = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

    public TopGearMinimap()
    {
        // Los scripts compilados al vuelo por SHVDN a partir de archivos .cs sueltos no tienen
        // un archivo de ensamblado real en disco, por lo que Assembly.Location está vacío. En su lugar,
        // localiza la carpeta "scripts" del juego a partir de la ruta del ejecutable en ejecución.
        scriptDir = Path.Combine(Application.StartupPath, "scripts");

        LoadIni();
        ApplyIniValues();

        mapSprite = new CustomSprite(Path.Combine(scriptDir, "TopGearMinimap/topgear.png"), mapScreenSize, mapScreenPos);
        pinSprite = new CustomSprite(Path.Combine(scriptDir, "TopGearMinimap/pin.png"), pinSize, mapScreenPos);

        Tick += OnTick;
    }

    /// <summary>
    /// Lector INI muy pequeño: secciones entre [Corchetes], líneas key=value,
    /// ";" o "#" para comentarios. No requiere dependencias externas.
    /// </summary>
    private void LoadIni()
    {
        string path = Path.Combine(scriptDir, "TopGearMinimap.ini");
        if (!File.Exists(path))
        {
            Notification.PostTicker("~y~TopGearMinimap.ini no encontrado, se usaran valores por defecto.", false);
            return;
        }

        string currentSection = "";
        foreach (var raw in File.ReadAllLines(path))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#"))
                continue;

            if (line.StartsWith("[") && line.EndsWith("]"))
            {
                currentSection = line.Substring(1, line.Length - 2).Trim();
                if (!ini.ContainsKey(currentSection))
                    ini[currentSection] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                continue;
            }

            int eq = line.IndexOf('=');
            if (eq < 0) continue;

            string key = line.Substring(0, eq).Trim();
            string value = line.Substring(eq + 1).Trim();

            if (!ini.ContainsKey(currentSection))
                ini[currentSection] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            ini[currentSection][key] = value;
        }
    }

    private float GetIniFloat(string section, string key, float defaultValue)
    {
        Dictionary<string, string> kv;
        string raw;
        if (ini.TryGetValue(section, out kv) && kv.TryGetValue(key, out raw))
        {
            float parsed;
            if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                return parsed;

            Notification.PostTicker("~r~Valor invalido en TopGearMinimap.ini [" + section + "] " + key + "=" + raw + ", usando " + defaultValue.ToString(CultureInfo.InvariantCulture), false);
        }
        return defaultValue;
    }

    private void ApplyIniValues()
    {
        float posX = GetIniFloat("Map", "PosX", mapScreenPos.X);
        float posY = GetIniFloat("Map", "PosY", mapScreenPos.Y);
        float w = GetIniFloat("Map", "Width", mapScreenSize.Width);
        float h = GetIniFloat("Map", "Height", mapScreenSize.Height);
        float pinW = GetIniFloat("Pin", "Width", pinSize.Width);
        float pinH = GetIniFloat("Pin", "Height", pinSize.Height);
        worldOffsetX = GetIniFloat("Circuit", "OffsetX", worldOffsetX);
        worldOffsetY = GetIniFloat("Circuit", "OffsetY", worldOffsetY);
        ON_TRACK_DISTANCE = GetIniFloat("Circuit", "OnTrackDistance", ON_TRACK_DISTANCE);

        mapScreenPos = new PointF(posX, posY);
        mapScreenSize = new SizeF(Math.Max(1f, w), Math.Max(1f, h));
        pinSize = new SizeF(Math.Max(1f, pinW), Math.Max(1f, pinH));
    }

    private bool IsNearTrack(float x, float y)
    {
        float best = float.MaxValue;
        int count = TRACK_X.Length;
        for (int i = 0; i < count - 1; i++)
        {
            float d = DistancePointToSegment(x, y, TRACK_X[i], TRACK_Y[i], TRACK_X[i + 1], TRACK_Y[i + 1]);
            if (d < best) best = d;
            if (best <= ON_TRACK_DISTANCE) return true; // salida anticipada
        }
        return best <= ON_TRACK_DISTANCE;
    }

    private static float DistancePointToSegment(float px, float py, float ax, float ay, float bx, float by)
    {
        float abx = bx - ax, aby = by - ay;
        float apx = px - ax, apy = py - ay;
        float lenSq = abx * abx + aby * aby;
        float t = lenSq > 0.0001f ? (apx * abx + apy * aby) / lenSq : 0f;
        t = Math.Max(0f, Math.Min(1f, t));
        float cx = ax + abx * t;
        float cy = ay + aby * t;
        float dx = px - cx, dy = py - cy;
        return (float)Math.Sqrt(dx * dx + dy * dy);
    }

    private void OnTick(object sender, EventArgs e)
    {
        if (!enabled)
            return;

        var rawPos = Game.Player.Character.Position;
        float wx = rawPos.X - worldOffsetX;
        float wy = rawPos.Y - worldOffsetY;

        if (!IsNearTrack(wx, wy))
            return;

        mapSprite.Draw();

        // Mundo -> espacio de píxeles del lienzo 972x972, norte hacia arriba, sin rotación.
        float px = OFF_X + (wx - MIN_X) * SCALE;
        float py = CANVAS - OFF_Y - (wy - MIN_Y) * SCALE;

        // Escala del lienzo de origen 972x972 al tamaño del mapa en pantalla.
        float sx = mapScreenPos.X + (px / CANVAS) * mapScreenSize.Width;
        float sy = mapScreenPos.Y + (py / CANVAS) * mapScreenSize.Height;

        pinSprite.Position = new PointF(sx - pinSize.Width / 2f, sy - pinSize.Height / 2f);
        pinSprite.Draw();
    }
}
