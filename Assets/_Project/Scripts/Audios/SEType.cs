/// <summary>
/// 効果音の種類。SO_SEData にこの値ごとの音を登録し、SEEvents で鳴らすときの名前にする。
/// </summary>
/// <remarks>
/// Inspector には数値で保存されるため、途中に差し込んだり並べ替えたりすると登録済みの音がずれる。
/// 新しい音は必ず一番下に、次の番号で足す。
/// </remarks>
public enum SEType
{
    None = 0,
    Explosion = 1,
    EnemyWarning = 2,
    EnemyAttack = 3,
    MainTargetBombPlant = 4,
    MainTargetBombExplosion = 5,
    Alarm = 6,
    EnemyHit = 7,
    EnemyKill = 8,
    ItemRecovery = 9,
    ResultOpen = 10,
    ResultCount = 11,
    ResultStamp = 12,
    ResultMiss = 13,
    UISelect = 14,
    UIConfirm = 15,
    ResultStampLow = 16,
    ShutterSlam = 17,
    NoiseIn = 18,
    NoiseOut = 19,
}
