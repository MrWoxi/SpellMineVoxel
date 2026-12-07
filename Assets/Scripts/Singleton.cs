using UnityEngine;


[DefaultExecutionOrder(-300)]
public abstract class Singleton<T> : MonoBehaviour where T : Singleton<T>
{
    public static T Main { get; private set; }
    protected virtual void Awake()
    {
        if (Main != null && Main != this) { Destroy(gameObject); return; }
        Main = (T)this;
    }
}
