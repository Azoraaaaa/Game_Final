using System.Collections;
using UnityEngine;

public class FistFight : MonoBehaviour, PlayerController.IWeaponHandler
{
    public float timer = 0f;
    public int FistFightVal;
    public Animator anim;

    private static readonly string[] attacks = { "SingleFist", "DoubleFist", "FirstFistKick", "KickCombo", "LeftKick" };
    private readonly AttackHits hits = new();
    private string currentAttack;

    private void OnEnable()
    {
        timer = 0f;
        anim.SetBool("FistFightActive", true);
    }

    private void Update()
    {
        if (currentAttack == null && PlayerController.WeaponAttackPressed())
        {
            timer = 0f;
            anim.SetBool("FistFightActive", true);
            FistFightVal = Random.Range(1, attacks.Length + 1);
            StartCoroutine(Attack(attacks[FistFightVal - 1]));
        }
        else
        {
            timer += Time.deltaTime;
            if (timer > 5f) anim.SetBool("FistFightActive", false);
        }
    }

    private IEnumerator Attack(string animationName)
    {
        currentAttack = animationName;
        hits.Clear();
        anim.SetBool(animationName, true);
        yield return new WaitForSeconds(animationName == "SingleFist" ? 0.8f : 0.4f);
        EndAttack();
    }

    internal void Hit(Collider other, float amount)
    {
        if (currentAttack != null && !PlayerController.ActionsLocked)
            hits.Hit(other, amount);
    }

    private void EndAttack()
    {
        if (currentAttack != null && anim != null) anim.SetBool(currentAttack, false);
        currentAttack = null;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        EndAttack();
    }

    public void QuitWeapon()
    {
        anim.SetBool("FistFightActive", false);
    }
}
