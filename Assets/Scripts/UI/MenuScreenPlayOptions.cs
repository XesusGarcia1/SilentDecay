using UnityEngine;

/// <summary>
/// Pantalla de opciones de partida: selección de dificultad, personaje y botones de inicio.
/// Los tamaños de mapa ya no se seleccionan (Hospital usa mapa estático y Túneles usa Mediano por defecto).
/// </summary>
public class MenuScreenPlayOptions : MonoBehaviour
{
    private MainMenuManager ctx;

    private readonly string[] difficulties = { "FÁCIL", "NORMAL", "DIFÍCIL" };

    private int selectedDifficultyIndex = 1;
    private int selectedCharacterIndex  = 0;

    public void Init(MainMenuManager manager)
    {
        ctx = manager;
        string character = PlayerPrefs.GetString("SelectedCharacter", "Male");
        selectedCharacterIndex = (character == "Female") ? 1 : 0;

        string savedDiff = PlayerPrefs.GetString("SelectedDifficulty", "NORMAL");
        selectedDifficultyIndex = savedDiff switch
        {
            "FACIL"   => 0,
            "DIFICIL" => 2,
            _         => 1
        };
    }

    private string targetScene = "Test_ModularHospital";
    private string targetLevelName = "NIVEL 1: HOSPITAL";

    public void SetTargetLevel(string sceneName, string levelName)
    {
        targetScene = sceneName;
        targetLevelName = levelName;
    }

    public void Draw(MenuStyles s)
    {
        // ─── Textos localizados ───────────────────────────────────────────────
        string title     = GetLocalized("AJUSTES DE LA PARTIDA", "GAME PARAMETERS", "AJUSTES DA PARTIDA", "ПАРАМЕТРЫ ИГРЫ");
        string diffLabel = GetLocalized("Dificultad de Supervivencia:", "Survival Difficulty:", "Dificuldade de Sobrevivência:", "Сложность выживания:");
        string startBtn  = GetLocalized("  [ EMPEZAR JUEGO ]", "  [ START GAME ]", "  [ INICIAR JOGO ]", "  [ НАЧАТЬ ИГРУ ]");
        string backBtn   = GetLocalized("  VOLVER A SELECCIÓN", "  BACK TO SELECTION", "  VOLTAR À SELEÇÃO", "  НАЗАД К ВЫБОРУ");

        GUILayout.Label($"{title}  •  {targetLevelName}", s.SectionHeader, GUILayout.Height(30));
        GUILayout.Space(30);

        GUILayout.BeginHorizontal();

        // ─── COLUMNA IZQUIERDA: Configuraciones ───
        GUILayout.BeginVertical(GUILayout.Width(500));

        // Dificultad
        GUILayout.Label(diffLabel, s.Label);
        GUILayout.Space(5);
        DrawSelector(s, GetLocalizedDiffs(), ref selectedDifficultyIndex);
        GUILayout.Space(8);
        GUILayout.Label(GetDiffDescription(), s.SubTitle);
        GUILayout.Space(30);

        // Selección de personaje
        string charLabel = GetLocalized("Seleccionar Personaje:", "Select Character:", "Selecionar Personagem:", "Выбор персонажа:");
        string[] charNames = { "ETHAN", "NORA" };

        GUILayout.Label(charLabel, s.Label);
        GUILayout.Space(5);
        DrawSelector(s, charNames, ref selectedCharacterIndex);
        GUILayout.Space(8);

        string charDesc = selectedCharacterIndex == 0
            ? GetLocalized("Personaje Masculino (Ethan)", "Male Character (Ethan)", "Personagem Masculino (Ethan)", "Мужской персонаж (Ethan)")
            : GetLocalized("Personaje Femenino (Nora)",   "Female Character (Nora)", "Personagem Feminino (Nora)",   "Женский персонаж (Nora)");

        GUILayout.Label(charDesc, s.SubTitle);

        GUILayout.EndVertical();

        GUILayout.Space(40); // Espacio entre columnas

        string tutBtn = GetLocalized("  [ JUGAR TUTORIAL ]", "  [ PLAY TUTORIAL ]", "  [ JOGAR TUTORIAL ]", "  [ ПРОЙТИ ОБУЧЕНИЕ ]");

        // ─── COLUMNA DERECHA: Botones de Acción ───
        GUILayout.BeginVertical();
        GUILayout.FlexibleSpace();

        if (MenuStyles.DrawButton(startBtn, s.PrimaryButton, ctx.CanAcceptInput, GUILayout.Height(62)))
        {
            ctx.PlayClickSound();
            int defaultSize = (targetScene == "TunnelsMap") ? 25 : 20;
            SaveAndLoad(targetScene, defaultSize);
        }
        GUILayout.Space(16);

        if (MenuStyles.DrawButton(tutBtn, s.Button, ctx.CanAcceptInput, GUILayout.Height(52)))
        {
            ctx.PlayClickSound();
            Time.timeScale = 1f;
            PlayerPrefs.SetString("SelectedDifficulty", DiffString());
            PlayerPrefs.SetString("SelectedCharacter",  selectedCharacterIndex == 0 ? "Male" : "Female");
            PlayerPrefs.SetFloat("MouseSensitivity",    ctx.mouseSensitivity);
            PlayerPrefs.SetFloat("MasterVolume",        ctx.masterVolume);
            PlayerPrefs.SetFloat("CamcorderAccumulatedTime", 0f);
            PlayerPrefs.Save();
            MainMenuManager.startedFromMenu = true;
            SceneLoader.LoadScene("TutorialScene");
        }
        GUILayout.Space(16);

        if (MenuStyles.DrawButton(backBtn, s.Button, ctx.CanAcceptInput, GUILayout.Height(52)))
        {
            ctx.PlayClickSound();
            ctx.GoTo(MainMenuManager.MenuState.LevelSelect);
        }

        GUILayout.FlexibleSpace();
        GUILayout.EndVertical();

        GUILayout.EndHorizontal();
    }

    private string GetLocalized(string es, string en, string pt, string ru)
    {
        if (LocalizationManager.Instance == null) return es;
        return LocalizationManager.Instance.GetIdiomaActual() switch
        {
            LocalizationManager.Idioma.ENGLISH   => en,
            LocalizationManager.Idioma.PORTUGUES => pt,
            LocalizationManager.Idioma.РУССКИЙ   => ru,
            _                                    => es
        };
    }

    // ─── Helpers ──────────────────────────────────────────────────────────────

    void DrawSelector(MenuStyles s, string[] labels, ref int index)
    {
        GUILayout.BeginHorizontal();
        for (int i = 0; i < labels.Length; i++)
        {
            GUIStyle st = (index == i) ? s.OptionSelected : s.OptionSelect;
            if (MenuStyles.DrawButton(labels[i], st, ctx.CanAcceptInput, GUILayout.Height(44)))
            {
                ctx.PlayClickSound();
                index = i;
            }
        }
        GUILayout.EndHorizontal();
    }

    string[] GetLocalizedDiffs()
    {
        if (LocalizationManager.Instance == null) return new[] { "FÁCIL", "NORMAL", "DIFÍCIL" };
        return LocalizationManager.Instance.GetIdiomaActual() switch
        {
            LocalizationManager.Idioma.ENGLISH   => new[] { "EASY", "NORMAL", "HARD" },
            LocalizationManager.Idioma.PORTUGUES => new[] { "FÁCIL","NORMAL", "DIFÍCIL" },
            LocalizationManager.Idioma.РУССКИЙ   => new[] { "ЛЕГКО", "НОРМАЛЬНО", "СЛОЖНО" },
            _                                    => new[] { "FÁCIL","NORMAL", "DIFÍCIL" }
        };
    }

    string GetDiffDescription()
    {
        return selectedDifficultyIndex switch
        {
            0 => GetLocalized(
                "Los monstruos son más lentos y tienen menor rango visual. Las baterías duran más tiempo.",
                "Monsters are slower with reduced vision. Flashlight batteries last longer.",
                "Os monstros são mais lentos com visão reduzida. As baterias duram mais.",
                "Монстры медленнее и видят хуже. Батарейки фонарика служат дольше."),
            2 => GetLocalized(
                "Los monstruos son extremadamente rápidos y agresivos. La linterna se agota más rápido.",
                "Monsters are extremely fast and aggressive. Flashlight drains faster.",
                "Os monstros são extremamente rápidos e agressivos. A lanterna acaba mais rápido.",
                "Монстры крайне быстры и агрессивны. Фонарик разряжается быстрее."),
            _ => GetLocalized(
                "Experiencia estándar. Velocidad de monstruos, detección de ruido y baterías calibradas.",
                "Standard experience. Monster speed, noise detection, and sanity calibrated for standard play.",
                "Experiência padrão. Velocidade dos monstros, detecção de ruído e sanidade equilibradas.",
                "Стандартный режим. Скорость монстров, реакция на шум и рассудок сбалансированы.")
        };
    }

    string DiffString() => selectedDifficultyIndex switch { 0 => "FACIL", 2 => "DIFICIL", _ => "NORMAL" };

    void SaveAndLoad(string scene, int width)
    {
        PlayerPrefs.SetInt("SelectedMapSize",       width);
        PlayerPrefs.SetString("SelectedDifficulty", DiffString());
        PlayerPrefs.SetString("SelectedCharacter",  selectedCharacterIndex == 0 ? "Male" : "Female");
        PlayerPrefs.SetFloat("MouseSensitivity",    ctx.mouseSensitivity);
        PlayerPrefs.SetFloat("MasterVolume",        ctx.masterVolume);
        PlayerPrefs.SetFloat("CamcorderAccumulatedTime", 0f);
        PlayerPrefs.Save();
        MainMenuManager.startedFromMenu = true;
        SceneLoader.LoadScene(scene);
    }

    static GUIStyle RedButton(MenuStyles s)
    {
        var st = new GUIStyle(s.Button);
        st.normal.textColor = s.BrandRed;
        st.hover.textColor  = Color.white;
        return st;
    }
}
