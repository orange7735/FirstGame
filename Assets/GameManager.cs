using UnityEngine.SceneManagement;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;
    public GameObject WinText;
    public AudioClip winSound;
    int totalCoins;
    int collectedCoins;
    bool iswin;
    void Awake()
    {
        Instance = this; 
    }
    private void Start()
    {
        totalCoins = FindObjectsOfType<Coin>().Length;
        if (WinText != null) WinText.SetActive(false);
        //开局先隐藏
    }
    public void AddCoin()
    {
        if (iswin) return;
        collectedCoins++;
   
        if(collectedCoins >= totalCoins)
        {
            iswin = true;
            if (WinText != null) WinText.SetActive(true);//显示胜利界面
            if (winSound != null)
                AudioSource.PlayClipAtPoint(winSound, Camera.main.transform.position);
        }
    }
    private void Update()
    {
        if(iswin && Input.GetKeyDown(KeyCode.R))
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

        }
    }
    private void OnGUI()
    {
        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = 28;
        style.normal.textColor = Color.white;
        GUI.Label(new Rect(20, 20, 400, 60), $"金币:{collectedCoins}/{totalCoins}", style);

    }

}