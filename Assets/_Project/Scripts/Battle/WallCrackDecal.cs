using UnityEngine;

/// <summary>
/// 壊せる壁に貼った「ひび割れ模様」の板に付ける目印。
/// 壁と同じ物の子にあるので、壁が割れたときは <see cref="WallDebrisSpawner"/> が壁と一緒に隠し、復活すると一緒に戻る。
/// WallDebrisSpawner はこの目印が付いた板のマテリアルを破片の色に使わない (破片が黒い模様の板にならないように)。
/// 付けるのは Bomb/Setup/Ship Map/Wall Look/2. Add Cracks To Breakable Walls。
/// </summary>
[DisallowMultipleComponent]
public class WallCrackDecal : MonoBehaviour
{
}
