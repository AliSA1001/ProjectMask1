using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

public class DialogueMarker : Marker, INotification
{
    public string node;

    public PropertyName id => new PropertyName("DialogueMarker");
}