using UnityEngine;
using System.Collections.Generic;
using System;
using System.Collections;

public class PlayerEffect : MonoBehaviour
{
    public enum Particle
    {
        Recovery,
    }

    [SerializeField, Tooltip("パーティクルたち")]
    private List<PlayerEffectParticle> _particleList;

    public void Play(Particle particle)
    {
        StartCoroutine(ParticlePlay(_particleList[(int)particle]));
    }

    private IEnumerator ParticlePlay(PlayerEffectParticle effectParticles)
    {
        effectParticles.ParticleObject.SetActive(true);

        for (int i = 0; i < effectParticles.ParticleObject.transform.childCount; i++)
        {
            if (effectParticles.ParticleObject.transform.GetChild(i).GetComponent<ParticleSystem>() == null)
                continue;

            effectParticles.ParticleObject.transform.GetChild(i).GetComponent<ParticleSystem>().Play();
        }

        yield return new WaitForSeconds(effectParticles.Life);

        effectParticles.ParticleObject.SetActive(false);
    }
}



[Serializable]
public class PlayerEffectParticle
{
    [SerializeField, Tooltip("パーティクルのオブジェクト")]
    private GameObject _particleObject;

    [SerializeField, Tooltip("パーティクルの生存時間")]
    private float _life = 1f;

    public GameObject ParticleObject => _particleObject;
    public float Life => _life;
}
