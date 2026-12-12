using System.Collections;
using UnityEngine;

public class SwordManager : MonoBehaviour, PlayerController.IWeaponHandler
{
    public int SwordAttackVal;
    public Animator anim;
    public PlayerController playerCon;
    public GameObject sword;
    public int damage;

    private static readonly string[] attacks = { "SingleAttackA", "SingleAttackB", "SingleAttackC", "TwoHitCombo", "ThreeHitCombo" };
    private SwordDamage blade;
    private string currentAttack;
    private float originalSpeed;

    private void OnEnable()
    {
        sword.SetActive(true);
        blade = sword.GetComponent<SwordDamage>();
        anim.SetBool("SwordAttackActive", true);
    }

    private void Update()
    {
        if (currentAttack == null && PlayerController.WeaponAttackPressed())
        {
            SwordAttackVal = Random.Range(1, attacks.Length + 1);
            StartCoroutine(Attack(attacks[SwordAttackVal - 1]));
        }
    }

    private IEnumerator Attack(string animationName)
    {
        currentAttack = animationName;
        originalSpeed = playerCon.movementSpeed;
        sword.GetComponent<Collider>().enabled = true;
        blade?.BeginSwing();
        anim.SetBool(animationName, true);
        playerCon.movementSpeed = 0f;
        anim.SetFloat("Speed", 0);
        yield return new WaitForSeconds(0.4f);
        EndAttack();
    }

    private void EndAttack()
    {
        if (currentAttack == null) return;
        if (blade != null) blade.EndSwing();
        if (anim != null) anim.SetBool(currentAttack, false);
        if (playerCon != null) playerCon.movementSpeed = originalSpeed;
        currentAttack = null;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        EndAttack();
    }

    public void QuitWeapon()
    {
        anim.SetBool("SwordAttackActive", false);
        sword.SetActive(false);
    }
}
