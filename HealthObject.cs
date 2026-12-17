using System;
using System.Collections.Generic;
using UnityEngine;

namespace minyee2913.Utils {
    public class HealthObject : MonoBehaviour
    {
        public enum Cause
        {
            None,
            Melee,
            Range,
            Skill,
            Aditional,
            More,
            NoIncrease,
        }
        public float MaxHealth, Health;

        public float Rate => MaxHealth > 0f ? Mathf.Clamp01(Health / MaxHealth) : 0f;

        public bool isDeath;
        /// <summary>0 보다 크면 피해로 체력이 최대 체력의 이 비율 아래로 내려가지 않는다 (튜토리얼 동안 쓰러지지 않게)</summary>
        public float guardRate;

        /// <summary>guardRate 바닥에 맞춰 이번 피해를 줄인다 (모든 배율이 붙은 최종 피해에 쓴다)</summary>
        public float GuardDamage(float damage)
        {
            if (guardRate <= 0f)
                return damage;
            float floor = Mathf.Max(1f, MaxHealth * guardRate);
            return Mathf.Clamp(Health - floor, 0f, damage);
        }

        public class OnDamageEv
        {
            public float Damage;
            public HealthObject attacker;
            public Cause cause;
            public bool cancel;
            public float critPer, critMultiple;
        }
        public class OnGiveDamageEv
        {
            public float Damage;
            public HealthObject target;
            public Cause cause;
            public bool isCrit;
            public float increaseDamage;
        }

        public class OnDamageFinalEv
        {
            public float Damage;
            public HealthObject attacker;
            public Cause cause;
            public float critPer, critMultiple;
            public bool isCrit;

            public OnDamageFinalEv(OnDamageEv ev)
            {
                Damage = ev.Damage;
                attacker = ev.attacker;
                cause = ev.cause;
                critPer = ev.critPer;
                critMultiple = ev.critMultiple;
            }
        }

        public class OnHealEv
        {
            public float value;
            public HealthObject healer;
            public bool cancel;
        }

        public bool SyncToStat;

        List<Action<OnDamageEv>> OnDamageEvents = new();
        List<Action<OnGiveDamageEv>> OnGiveDamageEvents = new();
        List<Action<OnGiveDamageEv>> OnGiveDamageFinalEvents = new();
        List<Action<OnGiveDamageEv>> OnKillEvents = new();
        List<Action<OnDamageFinalEv>> OnDamageFinalEvents = new();
        List<Action<OnDamageEv>> onDeathEvents = new();
        List<Action<OnHealEv>> onHealEvents = new();
        public StatController stat;
        void Awake()
        {
            stat = GetComponent<StatController>();
        }

        void Update()
        {
            if (stat != null && SyncToStat)
            {
                int maxHealth = (int)stat.GetResultValue("maxHealth");

                if (MaxHealth != maxHealth || MaxHealth == 0)
                {
                    ChangeMax(maxHealth);
                }
            }
        }

        public void ResetToMax()
        {
            Health = MaxHealth;
            isDeath = false;
        }

        public void Kill()
        {
            Health = 0;
            isDeath = true;
        }

        public void ChangeMax(int maxHealth)
        {
            if (maxHealth <= 0)
            {
                MaxHealth = 0;
                Health = 0;
                return;
            }

            float ratio = MaxHealth > 0f ? Mathf.Clamp01(Health / MaxHealth) : 1f;
            MaxHealth = maxHealth;
            Health = Mathf.Clamp(Mathf.RoundToInt(ratio * maxHealth), 0, maxHealth);
        }

        public void OnDamage(Action<OnDamageEv> ev)
        {
            OnDamageEvents.Add(ev);
        }
        public void OnGiveDamage(Action<OnGiveDamageEv> ev)
        {
            OnGiveDamageEvents.Add(ev);
        }
        public void OnGiveDamageFinal(Action<OnGiveDamageEv> ev)
        {
            OnGiveDamageFinalEvents.Add(ev);
        }
        public void OnKill(Action<OnGiveDamageEv> ev)
        {
            OnKillEvents.Add(ev);
        }
        public void OnDamageFinal(Action<OnDamageFinalEv> ev)
        {
            OnDamageFinalEvents.Add(ev);
        }
        public void OnDeath(Action<OnDamageEv> ev)
        {
            onDeathEvents.Add(ev);
        }
        public void OnHeal(Action<OnHealEv> ev) {
            onHealEvents.Add(ev);
        }

        public bool Heal(float val, HealthObject healer = null)
        {
            if (isDeath)
                return false;

            OnHealEv ev = new()
            {
                value = val,
                healer = healer,
            };

            foreach (var _ev in onHealEvents)
            {
                _ev.Invoke(ev);
            }

            if (ev.cancel)
            {
                return false;
            }

            Health += ev.value;

            if (Health > MaxHealth)
            {
                Health = MaxHealth;
            }

            return true;
        }

        public float GetDamage(float damage, HealthObject attacker, Cause cause = Cause.None, bool invokeEvents = true)
        {
            if (isDeath)
            {
                return -1;
            }

            if (attacker != null && invokeEvents)
            {
                OnGiveDamageEv Tev = new()
                {
                    Damage = damage,
                    target = this,
                    cause = cause,
                    isCrit = false
                };

                foreach (var _ev in attacker.OnGiveDamageEvents)
                {
                    _ev.Invoke(Tev);
                }

                if (cause != Cause.NoIncrease)
                    damage = (int)(Tev.Damage * (1 + Tev.increaseDamage * 0.01f));
            }

            OnDamageEv ev = new()
            {
                Damage = damage,
                attacker = attacker,
                cause = cause,
            };

            if (attacker?.stat != null)
            {
                ev.critPer = attacker.stat.GetResultValue("crit");
                ev.critMultiple = attacker.stat.GetResultValue("critMultiple");
            }

            if (invokeEvents)
            {
                foreach (var _ev in OnDamageEvents)
                    _ev.Invoke(ev);
            }

            if (ev.cancel)
            {
                return -1;
            }

            OnDamageFinalEv final = new(ev);

            float finalDam = ev.Damage;

            if (UnityEngine.Random.Range(0, 100f) <= final.critPer && cause != Cause.NoIncrease)
            {
                finalDam *= 1 + final.critMultiple * 0.01f;
                final.isCrit = true;
            }

            final.Damage = (int)finalDam;

            if (final.Damage <= 0)
                final.Damage = 1;

            if (invokeEvents)
            {
                foreach (var _ev in OnDamageFinalEvents)
                    _ev.Invoke(final);
            }

            final.Damage = GuardDamage(final.Damage);
            Health -= final.Damage;

            if (attacker != null && invokeEvents)
            {
                OnGiveDamageEv Tev = new()
                {
                    Damage = final.Damage,
                    target = this,
                    isCrit = final.isCrit,
                    cause = final.cause,
                };

                foreach (var _ev in attacker.OnGiveDamageFinalEvents)
                    _ev.Invoke(Tev);
            }

            if (Health <= 0)
            {
                isDeath = true;

                if (invokeEvents)
                {
                    OnGiveDamageEv Tev = new()
                    {
                        Damage = damage,
                        target = this,
                        isCrit = final.isCrit,
                        cause = cause,
                    };

                    if (attacker != null)
                    {
                        foreach (var _ev in attacker.OnKillEvents)
                            _ev?.Invoke(Tev);
                    }

                    foreach (var _ev in onDeathEvents)
                        _ev?.Invoke(ev);
                }
            }

            return final.Damage;
        }
    }
}
