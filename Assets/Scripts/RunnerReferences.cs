using Fusion;
using UnityEngine;

//sits on the runner prefab and holds its components so after instantiate we get them without GetComponent
public class RunnerReferences : MonoBehaviour
{
    [SerializeField] private NetworkRunner runner;
    [SerializeField] private NetworkSceneManagerDefault sceneManager;

    public NetworkRunner Runner => runner;
    public NetworkSceneManagerDefault SceneManager => sceneManager;
}
