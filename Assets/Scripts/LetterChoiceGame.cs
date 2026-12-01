
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LetterChoiceGame : MonoBehaviour
{
    [Header("Lesson Data")]
    [SerializeField] private LessonData lesson;
    [SerializeField]
    private MainGameLessonLoader lessonLoader;

    [SerializeField]
    private LessonData[] islandLessons =
    new LessonData[8];

    [Header("Screens")]
    [SerializeField] private SharedGamePanelUI sharedGamePanelUI;
    [SerializeField] private GameObject introPanel;
    [SerializeField] private GameObject quizPanel;
    [SerializeField] private GameObject letterHuntPanel;
    [SerializeField] private GameObject miniGamePanel;
    [SerializeField] private GameObject pictureHuntPanel;
    [SerializeField] private GameObject letterCatchPanel;

    [Header("Intro UI")]
    [SerializeField] private TMP_Text[] exampleTexts;
    [SerializeField] private Image[] exampleImages;
    [SerializeField] private Button[] exampleButtons;
    [SerializeField] private TMP_Text letterTitleText;
    [SerializeField] private LetterFormSlot[] letterFormSlots;
    [SerializeField] private Button[] introButtonsToLock;
    [SerializeField] private Button letterNameButton;
    [SerializeField] private Button letterSoundButton;

    [Header("Quiz UI")]
    [SerializeField] private TMP_Text feedbackText;
    [SerializeField] private TMP_Text[] choiceTexts;
    [SerializeField] private Button[] choiceButtons;
    [SerializeField] private Button[] choiceSoundButtons;
    [SerializeField] private QuizChoiceFeedback[] choiceFeedbacks;

    [Header("Letter Hunt UI")]
    [SerializeField] private LetterHuntGame letterHuntGame;

    [Header("Picture Hunt UI")]
    [SerializeField] private PictureHuntGame pictureHuntGame;
    [SerializeField]
    private TMP_Text pictureHuntInstructionLabel;

    [Header("Mini Game UI")]
    [SerializeField] private MemoryMatchGame memoryMatchGame;

    [Header("Bonus Game UI")]
    [SerializeField] private BonusGameManager bonusGameManager;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip clickSound;
    [SerializeField] private AudioClip quizInstructionAudio;
    [SerializeField] private AudioClip miniGameInstructionAudio;
    [SerializeField] private AudioClip letterHuntInstructionAudio;
    [SerializeField] private AudioClip pictureHuntInstructionAudio;
    [SerializeField] private AudioClip quizCorrectSound;
    [SerializeField] private AudioClip quizWrongSound;
    [SerializeField] private AudioClip completionSound;
    [SerializeField] private UIInputLock inputLock;
    [SerializeField] private GameAudioManager gameAudioManager;
    [SerializeField, Min(0f)] private float instructionLetterPause = 0.35f;

    private LessonStage currentStage;
    private int currentLetterIndex;

    [Header("Editor Testing")]
    [SerializeField, Min(0)]
    private int bonusGameTestLetterIndex;

    [Header("Test Lesson From Intro")]
    [SerializeField] private LessonData introTestLesson;

    [SerializeField, Min(0)]
    private int introTestLetterIndex;

    [Header("Island Story")]
    [SerializeField] private IslandStoryController islandStoryController;

    private bool testingLessonFromIntro;
    private readonly List<ExampleData> currentIntroExamples =
    new List<ExampleData>();
    private bool quizCompleted;
    private bool letterHuntCompleted;
    private bool pictureHuntCompleted;
    private bool miniGameCompleted;
    private bool quizVisited;
    private bool letterHuntVisited;
    private bool pictureHuntVisited;
    private bool miniGameVisited;
    private bool quizChecking;

    private Coroutine wrongAnswerRoutine;
    private Coroutine successSoundRoutine;
    private Coroutine introAudioRoutine;

    private void Start()
    {
        if (memoryMatchGame != null)
            memoryMatchGame.Completed += OnMiniGameCompleted;

        if (letterHuntGame != null)
            letterHuntGame.Completed += OnLetterHuntCompleted;

        if (pictureHuntGame != null)
            pictureHuntGame.Completed += OnPictureHuntCompleted;

        if (bonusGameManager != null)
            bonusGameManager.Completed += OnBonusGameCompleted;

        int islandIndex = SceneNavigator.SelectedIslandIndex;

        if (lessonLoader != null && lessonLoader.IsConfigured)
        {
            lesson = lessonLoader.LoadLesson(islandIndex);
        }
        else
        {
            if (islandLessons == null ||
                islandIndex < 0 ||
                islandIndex >= islandLessons.Length ||
                islandLessons[islandIndex] == null)
            {
                Debug.LogError(
                    "Lesson for the selected island is missing."
                );

                return;
            }

            lesson = islandLessons[islandIndex];
        }

        if (lesson == null || lesson.letters == null ||
    lesson.letters.Length == 0)
        {
            Debug.LogError("Lesson data is missing or empty.");
            return;
        }

        int selectedIndex =
     SceneNavigator.SelectedLetterIndex - islandIndex * 5;

        if (selectedIndex < 0 ||
            selectedIndex >= lesson.letters.Length)
        {
            Debug.LogError("Selected letter is outside this island's lesson.");
            return;
        }

        LoadLetter(selectedIndex);
        ShowIntro();
        PlayIntroLetterAudio();
    }

    private void OnDestroy()
    {
        if (memoryMatchGame != null)
            memoryMatchGame.Completed -= OnMiniGameCompleted;

        if (letterHuntGame != null)
            letterHuntGame.Completed -= OnLetterHuntCompleted;

        if (pictureHuntGame != null)
            pictureHuntGame.Completed -= OnPictureHuntCompleted;

        if (bonusGameManager != null)
            bonusGameManager.Completed -= OnBonusGameCompleted;
    }

    // Screen visibility is managed in one place.
    private void ShowScreen(GameObject targetPanel)
    {
        StopSuccessSounds();

        if (introPanel != null)
            introPanel.SetActive(introPanel == targetPanel);

        if (quizPanel != null)
            quizPanel.SetActive(quizPanel == targetPanel);

        if (letterHuntPanel != null)
            letterHuntPanel.SetActive(letterHuntPanel == targetPanel);

        if (pictureHuntPanel != null)
            pictureHuntPanel.SetActive(pictureHuntPanel == targetPanel);

        if (miniGamePanel != null)
            miniGamePanel.SetActive(miniGamePanel == targetPanel);

        if (letterCatchPanel != null)
            letterCatchPanel.SetActive(
                letterCatchPanel == targetPanel
            );
    }

    private void ShowStage(LessonStage stage, GameObject targetPanel)
    {
        currentStage = stage;

        if (sharedGamePanelUI != null)
            sharedGamePanelUI.ShowStage(stage);

        ShowScreen(targetPanel);
    }

    private void SetCompletionUI(bool completed)
    {
        if (sharedGamePanelUI != null)
            sharedGamePanelUI.SetCompletion(completed);
    }

    private void ShowRandomIntroExamples()
    {
        if (lesson == null ||
            lesson.letters == null ||
            lesson.letters.Length == 0)
        {
            return;
        }

        LetterData data =
            lesson.letters[currentLetterIndex];

        if (data.examples == null ||
            data.examples.Length == 0)
        {
            return;
        }

        List<ExampleData> newExamples =
            new List<ExampleData>();

        List<ExampleData> previousExamples =
            new List<ExampleData>();

        foreach (ExampleData example in data.examples)
        {
            if (example == null)
                continue;

            if (currentIntroExamples.Contains(example))
                previousExamples.Add(example);
            else
                newExamples.Add(example);
        }

        Shuffle(newExamples);
        Shuffle(previousExamples);

        // New words are shown first.
        // Previous words are used only if there are not enough new ones.
        newExamples.AddRange(previousExamples);

        int displayCount = Mathf.Min(
            exampleTexts.Length,
            exampleImages.Length,
            exampleButtons.Length
        );

        if (newExamples.Count < displayCount)
        {
            Debug.LogWarning(
                "Intro needs at least " +
                displayCount +
                " examples for this letter."
            );

            return;
        }

        currentIntroExamples.Clear();

        for (int i = 0; i < displayCount; i++)
        {
            ExampleData example = newExamples[i];

            currentIntroExamples.Add(example);

            PersianLetterHighlighter highlighter =
                exampleTexts[i]
                    .GetComponent<PersianLetterHighlighter>();

            if (highlighter != null)
            {
                if (data.IsSilentWaw)
                {
                    highlighter.SetSilentWawText(example.word);
                }
                else
                {
                    highlighter.SetText(
                        example.word,
                        data.GetGameForms()
                    );
                }
            }
            else
            {
                exampleTexts[i].text = example.word;
            }

            Debug.Log(
                $"Intro slot {i} | " +
                $"Word: {example.word} | " +
                $"Sprite: {(example.image != null ? example.image.name : "NULL")} | " +
                $"UI Image: {(exampleImages[i] != null ? exampleImages[i].name : "NULL")}"
            );

            exampleImages[i].sprite = example.image;

            Button exampleButton = exampleButtons[i];

            exampleButton.onClick.RemoveAllListeners();
            exampleButton.onClick.AddListener(
                () => PlayExampleAudio(example, exampleButton)
            );
        }
    }

    private void LoadLetter(int index)
    {
        if (lesson == null ||
            lesson.letters == null ||
            lesson.letters.Length == 0)
        {
            return;
        }

        StopSuccessSounds();

        currentLetterIndex = index;

        quizVisited = false;
        letterHuntVisited = false;
        pictureHuntVisited = false;
        miniGameVisited = false;

        quizCompleted = false;
        letterHuntCompleted = false;
        pictureHuntCompleted = false;
        miniGameCompleted = false;

        LetterData data = lesson.letters[currentLetterIndex];
        if (letterNameButton != null)
        {
            letterNameButton.gameObject.SetActive(
                data.IsTashdid ||
                (!data.IsVowel && !data.UsesWordCompleteGame)
            );
        }

        letterSoundButton.gameObject.SetActive(
            !data.IsTashdid && !data.IsSilentWaw
        );

        for (int i = 0; i < letterFormSlots.Length; i++)
        {
            if (data.forms != null && i < data.forms.Length)
            {
                LetterFormData form = data.forms[i];

                letterFormSlots[i].SetForm(
                    form.baseText,
                    form.markText
                );
            }
            else
            {
                letterFormSlots[i].Hide();
            }
        }

        currentIntroExamples.Clear();
        ShowRandomIntroExamples();

        string displayName =
            PersianLetterDisplay.GetText(data.letterName);

        letterTitleText.richText = true;

        letterTitleText.text =
            GameTexts.Get(
                "intro_title_prefix",
                "یادگیری <color=#C9443A>"
            ) +
            displayName +
            "</color>";

        if (data.UsesWordCompleteGame)
            SetCompletionUI(false);
        else
            ResetQuiz();
    }

    private void ResetQuiz()
    {
        StopSuccessSounds();

        quizCompleted = false;

        if (wrongAnswerRoutine != null)
        {
            StopCoroutine(wrongAnswerRoutine);
            wrongAnswerRoutine = null;
        }

        quizChecking = false;

        LetterData data = lesson.letters[currentLetterIndex];

        feedbackText.text = "";

        SetCompletionUI(false);

        if (choiceFeedbacks != null)
        {
            foreach (QuizChoiceFeedback feedback in choiceFeedbacks)
            {
                if (feedback != null)
                    feedback.ResetVisual();
            }
        }

        // Choose one valid form of the current letter.
        string correctForm = data.GetRandomGameForm();

        // Collect unique wrong choices.
        List<string> wrongChoices = new List<string>();

        if (data.choices != null)
        {
            foreach (string choice in data.choices)
            {
                if (string.IsNullOrWhiteSpace(choice) ||
                    data.IsGameForm(choice) ||
                    wrongChoices.Contains(choice))
                {
                    continue;
                }

                wrongChoices.Add(choice);
            }
        }

        int requiredWrongCount = choiceTexts.Length - 1;

        if (string.IsNullOrWhiteSpace(correctForm) ||
            requiredWrongCount < 0 ||
            wrongChoices.Count < requiredWrongCount)
        {
            DisableQuizCards();

            Debug.LogError(
                "Quiz needs valid Match Forms and enough distinct wrong Choices."
            );
            return;
        }

        Shuffle(wrongChoices);

        List<string> shuffledChoices = new List<string>
{
    correctForm
};

        for (int i = 0; i < requiredWrongCount; i++)
            shuffledChoices.Add(wrongChoices[i]);

        Shuffle(shuffledChoices);

        for (int i = 0; i < choiceTexts.Length; i++)
        {
            string choice = shuffledChoices[i];
            int choiceIndex = i;

            choiceTexts[i].text =
                PersianLetterDisplay.GetText(choice);

            choiceButtons[i].interactable = true;

            choiceButtons[i].onClick.RemoveAllListeners();

            choiceButtons[i].onClick.AddListener(
                () => CheckAnswer(choice, choiceIndex)
            );

            SetupQuizChoiceSound(i, choice);
        }
    }

    // Each card and its separate speaker share the same disabled state.
    private void DisableQuizCards()
    {
        if (choiceButtons != null)
        {
            foreach (Button button in choiceButtons)
                if (button != null) button.interactable = false;
        }

        if (choiceSoundButtons != null)
        {
            foreach (Button button in choiceSoundButtons)
                if (button != null) button.interactable = false;
        }
        // ResetQuiz restores each speaker only when its audio clip is available.
    }

    private void CheckAnswer(string selectedLetter, int choiceIndex)
    {
        if (quizChecking ||
            quizCompleted ||
            (gameAudioManager != null &&
            gameAudioManager.IsPlayingLocked))
        {
            return;
        }

        LetterData data = lesson.letters[currentLetterIndex];

        QuizChoiceFeedback selectedFeedback = null;

        if (choiceFeedbacks != null &&
            choiceIndex >= 0 &&
            choiceIndex < choiceFeedbacks.Length)
        {
            selectedFeedback = choiceFeedbacks[choiceIndex];
        }

        bool isCorrect = data.IsGameForm(selectedLetter);

        if (isCorrect)
        {
            quizChecking = true;

            PlayerRewardSystem.ReportCorrectAnswer(
                choiceButtons[choiceIndex].transform as RectTransform
            );

            feedbackText.text = "";
            SetCompletionUI(false);

            if (selectedFeedback != null)
                selectedFeedback.ShowCorrect();

            StopSuccessSounds();
            successSoundRoutine =
                StartCoroutine(PlayQuizSuccessSequence());

            DisableQuizCards();
        }
        else
        {
            PlayerRewardSystem.ReportWrongAnswer(
                choiceButtons[choiceIndex].transform as RectTransform
            );
            feedbackText.text = "";
            SetCompletionUI(false);

            wrongAnswerRoutine =
                StartCoroutine(ShowWrongAnswer(selectedFeedback));
        }
    }

    private IEnumerator PlayQuizSuccessSequence()
    {
        // Correct-answer sound stays locked.
        if (gameAudioManager != null && quizCorrectSound != null)
        {
            gameAudioManager.PlayLocked(quizCorrectSound);

            yield return new WaitWhile(
                () => gameAudioManager.IsPlayingLocked
            );
        }
        else if (audioSource != null && quizCorrectSound != null)
        {
            audioSource.PlayOneShot(quizCorrectSound);
            yield return new WaitForSeconds(quizCorrectSound.length);
        }

        quizCompleted = true;
        SetCompletionUI(true);

        // Completion sound does not lock the UI.
        if (audioSource != null && completionSound != null)
            audioSource.PlayOneShot(completionSound);

        successSoundRoutine = null;
    }

    private IEnumerator ShowWrongAnswer(
     QuizChoiceFeedback selectedFeedback)
    {
        quizChecking = true;

        if (selectedFeedback != null)
            selectedFeedback.ShowWrong();

        if (gameAudioManager != null && quizWrongSound != null)
        {
            gameAudioManager.PlayLocked(quizWrongSound);

            yield return new WaitWhile(
                () => gameAudioManager.IsPlayingLocked
            );
        }
        else
        {
            yield return new WaitForSeconds(0.6f);
        }

        if (selectedFeedback != null)
            selectedFeedback.ResetVisual();

        quizChecking = false;
        wrongAnswerRoutine = null;
    }
    private void StopSuccessSounds()
    {
        if (successSoundRoutine != null)
        {
            StopCoroutine(successSoundRoutine);
            successSoundRoutine = null;
        }

        if (gameAudioManager != null &&
            gameAudioManager.IsPlayingLocked)
        {
            gameAudioManager.StopAudio();
        }

        // Fallback for audio still using the old AudioSource.
        if (audioSource != null)
            audioSource.Stop();
    }

    private void PlayCompletionOnly()
    {
        StopSuccessSounds();

        if (audioSource != null && completionSound != null)
            audioSource.PlayOneShot(completionSound);
    }

    private void Shuffle<T>(List<T> items)
    {
        for (int i = 0; i < items.Count; i++)
        {
            int randomIndex =
                UnityEngine.Random.Range(i, items.Count);

            T temp = items[i];
            items[i] = items[randomIndex];
            items[randomIndex] = temp;
        }
    }

    // Intro
    public void ShowIntro()
    {
        ShowStage(LessonStage.Intro, introPanel);

        if (sharedGamePanelUI != null)
        {
            sharedGamePanelUI.SetNavigationVisibility(
                true,
                true,
                false
            );

            sharedGamePanelUI.SetCompletion(false);
            sharedGamePanelUI.SetRetryInteractable(true);
        }
    }

    private void PlayIntroLetterAudio()
    {
        if (introAudioRoutine != null)
        {
            StopCoroutine(introAudioRoutine);
            introAudioRoutine = null;
        }

        introAudioRoutine = StartCoroutine(
            PlayIntroLetterAudioSequence()
        );
    }

    private IEnumerator PlayIntroLetterAudioSequence()
    {
        SetIntroButtonsInteractable(false);
        // Wait for the first frame to render before starting narration.
        yield return new WaitForEndOfFrame();
        yield return new WaitForSecondsRealtime(0.35f);

        if (lesson == null ||
            lesson.letters == null ||
            currentLetterIndex < 0 ||
            currentLetterIndex >= lesson.letters.Length ||
            gameAudioManager == null)
        {
            SetIntroButtonsInteractable(true);
            introAudioRoutine = null;
            yield break;
        }

        LetterData data =
            lesson.letters[currentLetterIndex];

        List<AudioClip> clips =
            new List<AudioClip>();

        if (!data.IsVowel && data.letterNameAudio != null)
            clips.Add(data.letterNameAudio);

        if (!data.IsTashdid && data.letterSoundAudio != null)
            clips.Add(data.letterSoundAudio);

        if (clips.Count > 0)
        {
            gameAudioManager.PlayLockedSequence(
                clips.ToArray(),
                instructionLetterPause
            );

            yield return null;

            yield return new WaitWhile(
                () => gameAudioManager != null &&
                      gameAudioManager.IsPlayingLocked
            );
        }

        SetIntroButtonsInteractable(true);
        introAudioRoutine = null;
    }

    private void SetIntroButtonsInteractable(
        bool interactable)
    {
        if (introButtonsToLock == null)
            return;

        foreach (Button button in introButtonsToLock)
        {
            if (button != null)
                button.interactable = interactable;
        }
    }

    public void BackToIntro()
    {
        ShowIntro();
    }

    public void RefreshIntroExamples()
    {
        ShowRandomIntroExamples();
    }

    public void PlayLetterName()
    {
        LetterData data = lesson.letters[currentLetterIndex];

        if (data.IsVowel)
            return;

        if (gameAudioManager != null)
            gameAudioManager.PlayLocked(data.letterNameAudio);
    }

    public void PlayLetterSound()
    {
        LetterData data = lesson.letters[currentLetterIndex];

        if (data.IsTashdid)
            return;

        if (gameAudioManager != null)
            gameAudioManager.PlayLocked(data.letterSoundAudio);
    }

    private void PlayExampleAudio(
     ExampleData example,
     Button exampleButton)
    {
        if (example == null)
            return;

        PlayerRewardSystem.ReportLearningCardTap(
            exampleButton.transform as RectTransform
        );

        if (gameAudioManager != null)
            gameAudioManager.PlayLocked(example.audio);
    }

    public void PlayClickSound()
    {
        if (clickSound != null && audioSource != null)
            audioSource.PlayOneShot(clickSound);
    }


    private void PlayInstructionThenLetter(
        AudioClip instructionAudio,
        AudioClip letterAudio)
    {
        if (gameAudioManager == null)
            return;

        AudioClip[] sequence =
        {
        instructionAudio,
        letterAudio
    };

        gameAudioManager.PlayLockedSequence(
            sequence,
            instructionLetterPause
        );
    }
    // Quiz
    public void StartQuiz()
    {
        LetterData data = lesson.letters[currentLetterIndex];

        if (data.UsesWordCompleteGame)
        {
            StartMiniGame();
            return;
        }

        ShowStage(LessonStage.Quiz, quizPanel);

        if (sharedGamePanelUI != null)
        {
            sharedGamePanelUI.SetNavigationVisibility(
                true,
                true,
                true
            );

            sharedGamePanelUI.SetCompletion(quizCompleted);
        }

        if (!quizVisited)
        {
            quizVisited = true;
            PlayQuizInstruction();
        }
    }

    public void BackToQuiz()
    {
        StartQuiz();
    }

    public void RetryQuiz()
    {
        ResetQuiz();
    }

    public void PlayQuizInstruction()
    {
        LetterData data = lesson.letters[currentLetterIndex];

        PlayInstructionThenLetter(
            quizInstructionAudio,
            data.letterSoundAudio
        );
    }

    public void NextQuestion()
    {
        LetterData data = lesson.letters[currentLetterIndex];

        if (data.IsVowel)
            StartPictureHunt();
        else
            StartLetterHunt();
    }

    // Letter Hunt
    public void StartLetterHunt()
    {
        LetterData data = lesson.letters[currentLetterIndex];

        if (data.UsesWordCompleteGame)
        {
            StartMiniGame();
            return;
        }

        if (letterHuntPanel == null || letterHuntGame == null)
            return;

        ShowStage(LessonStage.LetterHunt, letterHuntPanel);

        if (sharedGamePanelUI != null)
        {
            sharedGamePanelUI.SetNavigationVisibility(
                true,
                true,
                true
            );

            sharedGamePanelUI.SetCompletion(letterHuntCompleted);
        }

        if (!letterHuntVisited)
        {
            letterHuntVisited = true;
            ResetLetterHunt();
            PlayLetterHuntInstruction();
        }
    }

    private void ResetLetterHunt()
    {
        if (letterHuntGame == null)
            return;

        StopSuccessSounds();

        letterHuntCompleted = false;

        SetCompletionUI(false);

        LetterData data = lesson.letters[currentLetterIndex];
        letterHuntGame.SetupGame(data);
    }

    private void OnLetterHuntCompleted()
    {
        letterHuntCompleted = true;

        SetCompletionUI(true);

        PlayCompletionOnly();
    }

    public void RetryLetterHunt()
    {
        ResetLetterHunt();
    }

    public void PlayLetterHuntInstruction()
    {
        LetterData data = lesson.letters[currentLetterIndex];

        PlayInstructionThenLetter(
            letterHuntInstructionAudio,
            data.letterNameAudio
        );
    }

    public void ContinueAfterLetterHunt()
    {
        StartPictureHunt();
    }

    public void BackToLetterHunt()
    {
        LetterData data = lesson.letters[currentLetterIndex];

        if (data.IsVowel)
            BackToQuiz();
        else
            StartLetterHunt();
    }

    // Picture Hunt
    public void StartPictureHunt()
    {
        LetterData data = lesson.letters[currentLetterIndex];

        if (data.UsesWordCompleteGame)
        {
            StartMiniGame();
            return;
        }
        if (pictureHuntPanel == null || pictureHuntGame == null)
            return;

        ShowStage(LessonStage.PictureHunt, pictureHuntPanel);

        UpdatePictureHuntInstructionText();

        if (sharedGamePanelUI != null)
        {
            sharedGamePanelUI.SetNavigationVisibility(
                true,
                true,
                true
            );

            sharedGamePanelUI.SetCompletion(pictureHuntCompleted);
        }

        if (!pictureHuntVisited)
        {
            pictureHuntVisited = true;
            ResetPictureHunt();
            PlayPictureHuntInstruction();
        }
    }

    private void ResetPictureHunt()
    {
        if (pictureHuntGame == null)
            return;

        StopSuccessSounds();

        pictureHuntCompleted = false;

        SetCompletionUI(false);

        LetterData data = lesson.letters[currentLetterIndex];
        pictureHuntGame.SetupGame(data, lesson.letters);
    }

    private void OnPictureHuntCompleted()
    {
        pictureHuntCompleted = true;

        SetCompletionUI(true);

        PlayCompletionOnly();
    }

    public void RetryPictureHunt()
    {
        ResetPictureHunt();
    }

    public void ContinueAfterPictureHunt()
    {
        StartMiniGame();
    }

    public void BackToPictureHunt()
    {
        StartPictureHunt();
    }

    // Memory Match
    public void StartMiniGame()
    {
        if (memoryMatchGame == null || miniGamePanel == null)
            return;

        ShowStage(LessonStage.MemoryMatch, miniGamePanel);

        if (sharedGamePanelUI != null)
        {
            sharedGamePanelUI.SetNavigationVisibility(
                true,
                true,
                true
            );

            sharedGamePanelUI.SetCompletion(miniGameCompleted);
        }


        if (!miniGameVisited)
        {
            miniGameVisited = true;
            ResetMiniGame();
            PlayMiniGameInstruction();
        }
    }

    private void ResetMiniGame()
    {
        if (memoryMatchGame == null)
            return;

        StopSuccessSounds();

        miniGameCompleted = false;

        SetCompletionUI(false);

        LetterData data = lesson.letters[currentLetterIndex];
        memoryMatchGame.SetupGame(data);
    }

    private void OnMiniGameCompleted()
    {
        miniGameCompleted = true;

        SetCompletionUI(true);

        PlayCompletionOnly();
    }

    public void RetryMiniGame()
    {
        ResetMiniGame();
    }

    public void PlayMiniGameInstruction()
    {
        if (gameAudioManager != null)
            gameAudioManager.PlayLocked(miniGameInstructionAudio);
    }

    public void ContinueAfterMiniGame()
    {
        StartBonusGame();
    }

    public void StartBonusGame()
    {
        if (letterCatchPanel == null ||
            bonusGameManager == null ||
            lesson == null ||
            lesson.letters == null)
        {
            return;
        }

        ShowStage(
            LessonStage.LetterCatch,
            letterCatchPanel
        );

        bonusGameManager.SetupGame(
            lesson,
            currentLetterIndex
        );
    }

    private void OnBonusGameCompleted()
    {
        if (testingLessonFromIntro)
        {
            bonusGameManager?.StopBonusGame();
            LoadLetter(currentLetterIndex);
            ShowIntro();
            PlayIntroLetterAudio();
            return;
        }

        const int lettersPerIsland = 5;
        const int totalIslands = 8;

        int islandIndex = SceneNavigator.SelectedIslandIndex;

        int globalLetterIndex =
            islandIndex * lettersPerIsland + currentLetterIndex;

        if (PlayerProfileManager.Instance != null)
        {
            PlayerProfileManager.Instance.MarkLetterCompleted(
                globalLetterIndex,
                lettersPerIsland * totalIslands
            );
        }

        bool isLastLetterOfIsland =
     currentLetterIndex == lettersPerIsland - 1;

        if (isLastLetterOfIsland &&
            islandStoryController != null &&
            islandStoryController.TryBegin(islandIndex))
        {
            bonusGameManager?.StopBonusGame();
            return;
        }

        UnityEngine.SceneManagement.SceneManager.LoadScene(
            "IslandView"
        );
    }

    public void PlayPictureHuntInstruction()
    {
        LetterData data = lesson.letters[currentLetterIndex];

        if (data == null)
            return;

        UpdatePictureHuntInstructionText();

        if (data.pictureHuntInstructionAudio != null)
        {
            PlayInstructionThenLetter(
                data.pictureHuntInstructionAudio,
                data.letterSoundAudio
            );

            return;
        }

        if (data.pictureHuntMode ==
            PictureHuntMode.ContainsTargetSound)
        {
            // Do not play the "starts with" instruction here.
            PlayInstructionThenLetter(
                null,
                data.letterSoundAudio
            );

            return;
        }

        PlayInstructionThenLetter(
            pictureHuntInstructionAudio,
            data.letterSoundAudio
        );
    }

    public void SharedHome()
    {
        StopAllCoroutines();
        StopSuccessSounds();

        if (gameAudioManager != null)
            gameAudioManager.StopAudio();

        Time.timeScale = 1f;

        UnityEngine.SceneManagement.SceneManager.LoadScene(
            "ProfileSelection"
        );
    }

    public void SharedBack()
    {
        switch (currentStage)
        {
            case LessonStage.Intro:
                StopAllCoroutines();
                StopSuccessSounds();

                if (gameAudioManager != null)
                    gameAudioManager.StopAudio();

                UnityEngine.SceneManagement.SceneManager.LoadScene(
                    "IslandView"
                );
                break;

            case LessonStage.Quiz:
                BackToIntro();
                break;

            case LessonStage.LetterHunt:
                BackToQuiz();
                break;

            case LessonStage.PictureHunt:
                BackToLetterHunt();
                break;

            case LessonStage.MemoryMatch:
                if (lesson.letters[currentLetterIndex].UsesWordCompleteGame)
                    BackToIntro();
                else
                    BackToPictureHunt();

                break;
        }
    }

    public void SharedRetry()
    {
        switch (currentStage)
        {
            case LessonStage.Intro:
                RefreshIntroExamples();
                break;

            case LessonStage.Quiz:
                RetryQuiz();
                break;

            case LessonStage.LetterHunt:
                RetryLetterHunt();
                break;

            case LessonStage.PictureHunt:
                RetryPictureHunt();
                break;

            case LessonStage.MemoryMatch:
                RetryMiniGame();
                break;
        }
    }

    public void SharedNext()
    {
        switch (currentStage)
        {
            case LessonStage.Quiz:
                NextQuestion();
                break;

            case LessonStage.LetterHunt:
                ContinueAfterLetterHunt();
                break;

            case LessonStage.PictureHunt:
                ContinueAfterPictureHunt();
                break;

            case LessonStage.MemoryMatch:
                ContinueAfterMiniGame();
                break;
        }
    }

    private void UpdatePictureHuntInstructionText()
    {
        LetterData data = lesson.letters[currentLetterIndex];

        if (pictureHuntInstructionLabel == null || data == null)
            return;

        string instruction = data.pictureHuntInstructionText;

        if (string.IsNullOrWhiteSpace(instruction))
        {
            instruction =
                data.pictureHuntMode ==
                PictureHuntMode.ContainsTargetSound
                    ? GameTexts.Get(
                        "picture_hunt_contains_instruction",
                        "کدوم کلمه‌ها این صدا رو دارن؟"
                    )
                    : GameTexts.Get(
                        "picture_hunt_starts_instruction",
                        "کدوم کلمه‌ها با این نشانه شروع می‌شن؟"
                    );
        }

        pictureHuntInstructionLabel.text = instruction;
    }

#if UNITY_EDITOR
    /// <summary>
    /// Opens a random bonus game directly with the
    /// selected test letter inside the Unity Editor.
    /// </summary>
    [ContextMenu("Test Random Bonus Game")]
    private void TestRandomBonusGame()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning(
                "Enter Play Mode before testing the bonus game."
            );

            return;
        }

        if (lesson == null ||
            lesson.letters == null ||
            lesson.letters.Length == 0)
        {
            Debug.LogWarning(
                "Lesson data is missing or has no letters."
            );

            return;
        }

        currentLetterIndex = Mathf.Clamp(
            bonusGameTestLetterIndex,
            0,
            lesson.letters.Length - 1
        );

        StartBonusGame();
    }
#endif

    private AudioClip GetQuizChoiceAudio(string choice)
    {
        LetterData currentData =
            lesson.letters[currentLetterIndex];

        if (currentData.IsGameForm(choice))
            return currentData.letterSoundAudio;

        AudioClip clip = FindChoiceAudioInLesson(
            lesson,
            choice
        );

        if (clip != null)
            return clip;

        return lessonLoader != null
            ? lessonLoader.FindChoiceAudio(choice)
            : null;
    }

    private AudioClip FindChoiceAudioInLesson(
        LessonData lessonData,
        string choice)
    {
        if (lessonData == null ||
            lessonData.letters == null)
        {
            return null;
        }

        foreach (LetterData letter in lessonData.letters)
        {
            if (letter != null &&
                letter.IsGameForm(choice) &&
                letter.letterSoundAudio != null)
            {
                return letter.letterSoundAudio;
            }
        }

        return null;
    }

    private void SetupQuizChoiceSound(
        int index,
        string choice)
    {
        if (choiceSoundButtons == null ||
            index >= choiceSoundButtons.Length)
        {
            return;
        }

        Button soundButton = choiceSoundButtons[index];

        if (soundButton == null)
            return;

        AudioClip clip = GetQuizChoiceAudio(choice);

        soundButton.onClick.RemoveAllListeners();

        soundButton.interactable =
            clip != null && gameAudioManager != null;

        soundButton.onClick.AddListener(
            () => PlayQuizChoiceSound(index, clip)
        );
    }

    private void PlayQuizChoiceSound(
        int index,
        AudioClip clip)
    {
        if (currentStage != LessonStage.Quiz ||
            quizCompleted ||
            quizChecking ||
            clip == null ||
            gameAudioManager == null ||
            gameAudioManager.IsPlayingLocked)
        {
            return;
        }

        if (choiceButtons == null ||
            index < 0 ||
            index >= choiceButtons.Length ||
            choiceButtons[index] == null ||
            !choiceButtons[index].interactable)
        {
            return;
        }

        gameAudioManager.PlayLocked(clip);
    }

#if UNITY_EDITOR
    [ContextMenu("Test Lesson From Intro")]
    private void TestLessonFromIntro()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("Enter Play Mode first.");
            return;
        }

        if (introTestLesson == null ||
            introTestLesson.letters == null ||
            introTestLetterIndex < 0 ||
            introTestLetterIndex >= introTestLesson.letters.Length ||
            introTestLesson.letters[introTestLetterIndex] == null)
        {
            Debug.LogWarning(
                "Assign Intro Test Lesson and a valid letter index."
            );
            return;
        }

        if (bonusGameManager != null)
            bonusGameManager.StopBonusGame();

        StopAllCoroutines();
        StopSuccessSounds();

        introAudioRoutine = null;
        wrongAnswerRoutine = null;
        successSoundRoutine = null;

        testingLessonFromIntro = true;
        lesson = introTestLesson;

        LoadLetter(introTestLetterIndex);
        ShowIntro();
        PlayIntroLetterAudio();
    }
#endif
}
