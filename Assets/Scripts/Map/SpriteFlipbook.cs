using UnityEngine;

namespace MemoryLabyrinth.Map
{
    /// <summary>스프라이트 몇 장을 차례로 돌려 보여 주는 간단한 애니메이션 (횃불 불꽃 등).</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class SpriteFlipbook : MonoBehaviour
    {
        public Sprite[] frames;
        public float framesPerSecond = 8f;
        [Tooltip("시작 프레임을 랜덤으로 (여러 개가 똑같이 깜빡이지 않게)")]
        public bool randomStart = true;

        SpriteRenderer sr;
        float t;

        void Start()
        {
            sr = GetComponent<SpriteRenderer>();
            if (randomStart && frames != null && frames.Length > 0) t = Random.value * frames.Length / Mathf.Max(0.01f, framesPerSecond);
        }

        void Update()
        {
            if (frames == null || frames.Length == 0) return;
            t += Time.deltaTime;
            int i = (int)(t * framesPerSecond) % frames.Length;
            if (sr.sprite != frames[i]) sr.sprite = frames[i];
        }
    }
}
