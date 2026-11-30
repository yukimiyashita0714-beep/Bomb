using System;
using System.Collections.Generic;
using UnityEngine;

public class EnemyItemDrop : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField, Tooltip("アイテムのデータ")]
    private ItemData _data;

    [SerializeField, Tooltip("倒れた瞬間を検知する")]
    private EnemyHealth _enemyHealth;

    [SerializeField, Tooltip("落とすものリスト")]
    private List<EnemyItemDropDetails> _itemDrops;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void OnEnable()
    {
        if (_enemyHealth == null)
        {
            return;
        }

        _enemyHealth.OnDied += ItemDrop;
    }

    private void OnDisable()
    {
        if (_enemyHealth == null)
        {
            return;
        }

        _enemyHealth.OnDied -= ItemDrop;
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private void ItemDrop()
    {
        var randomNumber = UnityEngine.Random.Range(0, 101);

        foreach (var item in _itemDrops)
        {
            if (item._minParcent <= randomNumber &&
                randomNumber < item._maxParcent)
            {
                var dropItem = Instantiate(item._item);
                dropItem.transform.position = transform.position + _data.DropPos;
                
                if (dropItem.TryGetComponent<Rigidbody>(out Rigidbody rb))
                {
                    var randomVel = new Vector3(
                        UnityEngine.Random.Range(-_data.DropRandomVel.x, _data.DropRandomVel.x),
                        UnityEngine.Random.Range(-_data.DropRandomVel.y, _data.DropRandomVel.y),
                        UnityEngine.Random.Range(-_data.DropRandomVel.z, _data.DropRandomVel.z));

                    var vel = transform.TransformDirection(_data.DropVel + _data.DropRandomVel);

                    rb.AddForce(vel, ForceMode.Impulse);
                }
            }
        }
    }

    // ==========================================
    // Animator
    // ==========================================
}

[Serializable]
public class EnemyItemDropDetails
{
    [Header("アイテム")]
    [Tooltip("アイテムドロップするプレファブ")] public Transform _item;
    [Header("ドロップ確率 (0 ～ 100)")]
    [Tooltip("ドロップ確率の下の値")] public float _minParcent = 0;
    [Tooltip("ドロップ確率の上の値")] public float _maxParcent = 50;
}