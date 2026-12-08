using Maro.UILineDrawer;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class Node : MonoBehaviour
{
    [SerializeField] Image icon;
    [SerializeField] Image frame;

    [SerializeField] Sprite iconSprite;
    [SerializeField] Sprite frameSprite;

    [SerializeField] Node parent;
    public List<Node> children = new();


    public RectTransform Rect => (RectTransform)transform;

    public Vector2 Position
    {
        get => Rect.anchoredPosition;
        set => Rect.anchoredPosition = value;
    }


    private void Start()
    {
        UpdateImage();
    }
    public void UpdateImage()
    {
        if(iconSprite != null && icon != null)
        icon.sprite = iconSprite;

        if (frameSprite != null && frame != null)
        frame.sprite = frameSprite;
    }

}

