using UnityEngine;

public class Singleton<T> : MonoBehaviour where T : Singleton<T>
{
    public static T Instance { get; private set; }

    /// <summary>true = bertahan antar scene. Default false: ikut hancur bersama scene-nya.</summary>
    protected virtual bool Persistent => false;

    protected virtual void Awake()
    {
        if (Persistent)
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            DontDestroyOnLoad(gameObject);
        }

        Instance = (T)this; // untuk manager per-scene, instance terbaru selalu menang
    }

    protected virtual void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}