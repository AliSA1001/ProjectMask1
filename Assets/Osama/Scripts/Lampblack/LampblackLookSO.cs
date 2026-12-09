using UnityEngine;

// one visual direction: the keyword that switches it on in the Lampblack shader and all its numbers.
// Each direction has its own class (LampblackOilSO ...) and its own asset in Data/Lampblack
public abstract class LampblackLookSO : ScriptableObject
{
    // the keyword in LampblackLit.shader
    public abstract string Keyword { get; }

    // which pass of LampblackPost.shader
    public abstract int PostPass { get; }

    // hands every number and texture over, by the name it has in the shader
    public abstract void Send(LampblackGlobals shader);

#if UNITY_EDITOR
    // changing a number in the inspector shows right away, playing or not
    private void OnValidate()
    {
        LampblackLook.Refresh();
        UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
        UnityEditor.SceneView.RepaintAll();
    }
#endif
}
