using UnityEngine;

namespace Descent.Presentation
{
    /// <summary>Single prototype observer; the five selectable camera rigs belong to Division 4.</summary>
    [DefaultExecutionOrder(200)]
    public sealed class FollowCamera : MonoBehaviour
    {
        [SerializeField] private Transform aircraft;
        [SerializeField] private Vector3 offset = new Vector3(35, 24, -95);

        private void LateUpdate()
        {
            if (aircraft == null) return;
            transform.position = aircraft.position + offset;
            transform.LookAt(aircraft.position + new Vector3(0, 5, 130), Vector3.up);
        }
    }
}
