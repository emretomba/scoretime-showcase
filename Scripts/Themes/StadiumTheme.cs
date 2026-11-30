using UnityEngine;

[CreateAssetMenu(fileName = "StadiumTheme", menuName = "Game/Stadium Theme")]
public class StadiumTheme : ScriptableObject
{
    [Header("Identity")]
    public string themeName;

    [Header("Field")]
    public Texture2D fieldTexture;
    public Color neonColor = Color.white;

    [Header("Crowd Frames")]
    public Texture2D crowdIdle;
    public Texture2D crowdIdleAlt;
    public Texture2D crowdCheer;   // Goal
    public Texture2D crowdCheerAlt;
    public Texture2D crowdBoo;     // Miss

    [Header("Ad Board")]
    public Material adBoardMaterial;
    public Material logoMaterial;

    [Header("Goal")]
    public Material goalPostMaterial;
    public Material goalNetMaterial;

    [Header("Letterbox")]
    public Sprite letterboxBackground;

    public bool logoFlicker = false;
}