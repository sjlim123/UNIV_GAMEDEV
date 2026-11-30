using UnityEngine;

// F 키로 상호작용할 수 있는 모든 물체의 부모 클래스
public abstract class Interactable : MonoBehaviour
{
    public abstract string Prompt { get; }
    public virtual bool CanInteract => true;
    // 조준 설명 줄: Tip이 켜져 있으면 [F] 안내 아래에 흐리게 한 문장 (null이면 없음). 숫자는 GameBalance·상수에서 읽는다
    public virtual string Info => null;
    public abstract void Interact(PlayerInteractor player);
}

public interface IDamageable
{
    void TakeDamage(float amount, Vector3 direction);
}
