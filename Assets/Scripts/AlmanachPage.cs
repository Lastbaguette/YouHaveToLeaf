using UnityEngine;

[CreateAssetMenu(fileName = "AlmanachPage", menuName = "Scriptable Objects/AlmanachPage")]
public class AlmanachPage : ScriptableObject
{
    public string titre;
    [TextArea(3,10)]
    public string description;
    public string tip;
    public Sprite image;

}
