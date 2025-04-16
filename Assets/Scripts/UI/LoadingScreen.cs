using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class LoadingScreen : MonoBehaviour
{
    public enum LoadingState
    {
        GeneratingWorld,
        CreatingTerrain,
        PlacingTerrain,
        CreatingBuildableAreas,
        GeneratingSettlements,
        CreatingRoads,
        Complete
    }

    [Header("UI References")]
    [SerializeField] private CanvasGroup canvasGroup;
    
    [SerializeField] private TextMeshProUGUI loadingText;
    [SerializeField] private TextMeshProUGUI progressText;
    [SerializeField] private Slider progressBar;
    
    [Header("Text Settings")]
    [SerializeField] private Color textColor = Color.white;
    
    [SerializeField] private float animationSpeed = 3f;
    [SerializeField] private string loadingPrefix = "LOADING: ";
    
    [Header("Animation Settings")]
    [SerializeField] private float fadeSpeed = 2f;

    private static LoadingScreen _instance;
    private float _currentProgress;
    private float _targetProgress;
    private string _currentMessage = "";
    private bool _isActive;

    private readonly string[] _stateMessages =
    {
        "GENERATING WORLD",
        "CREATING TERRAIN",
        "PLACING TERRAIN",
        "CREATING BUILDABLE AREAS",
        "GENERATING SETTLEMENTS",
        "CREATING ROADS",
        "WORLD GENERATION COMPLETE"
    };

    public static LoadingScreen Instance
    {
        get
        {
            if (_instance) return _instance;
            _instance = FindObjectOfType<LoadingScreen>();
            if (!_instance)
            {
                Debug.LogError("No LoadingScreen found in the scene!");
            }
            
            return _instance;
        }
    }

    private void Awake()
    {
        if (!_instance)
        {
            _instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else if (_instance != this)
        {
            Destroy(gameObject);
            return;
        }

        // Ensure we have a CanvasGroup
        if (!canvasGroup)
        {
            canvasGroup = GetComponent<CanvasGroup>();
            if (!canvasGroup)
            {
                canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }
        }

        // Setup text components
        if (loadingText)
        {
            loadingText.color = textColor;
            loadingText.fontSize = 14;
            loadingText.alignment = TextAlignmentOptions.Center;
        }

        if (progressText)
        {
            progressText.color = textColor;
            progressText.fontSize = 24;
            progressText.alignment = TextAlignmentOptions.Center;
        }

        // Initially hide the loading screen
        Hide(true);
    }

    private void Update()
    {
        if (!_isActive) return;

        // Smoothly update progress bar
        if (!Mathf.Approximately(_currentProgress, _targetProgress))
        {
            _currentProgress = Mathf.Lerp(_currentProgress, _targetProgress, Time.deltaTime * 5f);
            if (progressBar)
            {
                progressBar.value = _currentProgress;
            }
            
            if (progressText)
            {
                progressText.text = $"{Mathf.Round(_currentProgress * 100)}%";
            }
        }

        // Update loading text animation
        if (!loadingText || string.IsNullOrEmpty(_currentMessage)) return;
        var dots = Mathf.PingPong(Time.time * animationSpeed, 3);
        var dotsString = new string('.', (int)dots);
        loadingText.text = $"{loadingPrefix}{_currentMessage}{dotsString}";
    }

    public void Show()
    {
        _isActive = true;
        StopAllCoroutines();
        StartCoroutine(FadeCanvasGroup(1f));
        
        // Reset progress
        _currentProgress = 0f;
        _targetProgress = 0f;
        if (progressBar)
        {
            progressBar.value = 0f;
        }
        
        // Block raycasts to prevent user interaction
        if (canvasGroup)
        {
            canvasGroup.blocksRaycasts = true;
            canvasGroup.interactable = true;
        }

        // Set initial message
        UpdateState(LoadingState.GeneratingWorld);
    }

    public void Hide(bool immediate = false)
    {
        if (immediate)
        {
            if (canvasGroup)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }
            
            _isActive = false;
        }
        else
        {
            StartCoroutine(HideRoutine());
        }
    }

    private IEnumerator HideRoutine()
    {
        yield return StartCoroutine(FadeCanvasGroup(0f));
        
        if (canvasGroup)
        {
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }
        
        _isActive = false;
    }

    private IEnumerator FadeCanvasGroup(float targetAlpha)
    {
        if (!canvasGroup) yield break;

        var startAlpha = canvasGroup.alpha;
        var elapsedTime = 0f;

        while (elapsedTime < 1f)
        {
            elapsedTime += Time.deltaTime * fadeSpeed;
            canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, elapsedTime);
            yield return null;
        }

        canvasGroup.alpha = targetAlpha;
    }

    public void UpdateProgress(float progress)
    {
        _targetProgress = Mathf.Clamp01(progress);
    }

    public void UpdateState(LoadingState state)
    {
        _currentMessage = _stateMessages[(int)state];
    }
} 