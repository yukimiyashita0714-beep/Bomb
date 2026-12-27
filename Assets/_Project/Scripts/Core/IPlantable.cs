namespace Bomb.Core
{
    /// <summary>
    /// 爆弾を設置できる相手。プレイヤーの設置モーションに合わせて、処理を2回に分けて呼ぶ。
    ///   AttachBomb()    : 爆弾が手から離れた瞬間。見た目と設置音だけを変える。手で置いた爆弾が床に残るなら true を渡す。
    ///   CompletePlant() : 立ち上がった後。設置後のフェーズ (カメラ・タイマー・敵) に進める。
    /// モーション無しで一度に設置するときは、今までどおり Interact() を呼ぶ。
    /// </summary>
    public interface IPlantable : IInteractable
    {
        void AttachBomb(bool isBombPlacedByHand);

        void CompletePlant();
    }
}
