# Hệ thống nhiệm vụ

Nguồn: tài liệu "Đặc tả NPC và Nhiệm vụ" v1.0. Đã làm Q001–Q010 và SQ001–SQ006. Chưa làm SQ007, TR01–TR02, Bảng cáo thị.

## Menu `Tools/Elementia/Quests`

| Menu | Việc |
|---|---|
| Build Data | Sinh QuestSO, QuestDatabase, gán `enemyId` cho prefab quái. **Ghi đè** asset, nên sửa nội dung trong `Editor/Quests/QuestContentBuilder.cs` |
| Build UI | Gắn thẻ nhiệm vụ, nút tương tác, thông báo vào GameplayHud, dựng hộp thoại |
| Setup Scene | Đặt NPC, địa điểm, vật nhiệm vụ, cổng, lối đi vào map rồi dựng NavMesh. Chỉ thêm thứ còn thiếu, không dời thứ đã chỉnh tay |
| Bake Paths | Chỉ dựng lại NavMesh. Chạy sau mỗi lần sửa địa hình, nhà, đá |
| Reset Save | Xóa tiến độ để chơi lại từ Q001 |
| Area Gates Enabled | Bật/tắt chặn khu vực. Đổi khi đang Play thì có tác dụng ngay nhưng chỉ cho lần chơi đó; đổi ngoài Play thì lưu scene để giữ |

Trên `---QUESTS---/QuestManager`: tắt **Gates Enabled** để đi khắp map, tắt **Use Save** để lần Play nào cũng bắt đầu lại.

## Model NPC

Mỗi NPC trong scene giữ khung `NPC_Capsule` (tên, biểu tượng), object con `Content/Model` là prefab trong `03_Prefabs/NPC`.

| NPC | Prefab | Idle |
|---|---|---|
| Bramwell | `NPC_Bramwell` | `NPC_Idle_Staff` |
| Mirel | `NPC_Mirel` | `NPC_Idle` |
| Rowan | `NPC_Rowan` | `NPC_Idle_Bow` (cung ở tay trái) |
| Pell, Bolt | `NPC_Pell`, `NPC_Bolt` | `NPC_Idle_Tool` |
| Lính canh cầm giáo / tay không | `NPC_Guard_Spear`, `NPC_Guard` | `NPC_Idle_Staff`, `NPC_Idle` |
| Elderthorn, Kael | Dùng lại model hero Mộc, Hỏa | Idle của hero |
| Lumi | `NPC_Lumi` (`---QUESTS---/NPC_Lumi`) | `Lumi_Idle`, `Lumi_Talk`, `Lumi_Fly` |

- File nguồn Blender: `NPC.blend`, cạnh `VFX_SKILL.blend`. Rig để làm animation là Auto-Rig Pro (object `rig`), action đặt tên `NPC_ARP_*`. Sửa xong chạy text `EXPORT_UNITY.py` trong Blender: nó bake sang bộ xương game `NPC_Rig` và xuất lại các file `NPC_VN_*.fbx`. Không dùng nút Export của Auto-Rig Pro 3.72, vì bản này chưa chạy được trên Blender 5.1.
- FBX ở `02_Art/3D/NPC`. Rig Humanoid, Avatar lấy từ `NPC_VN_Guard.fbx`, nên dùng được clip Humanoid như Mixamo.
- Lumi có rig riêng (Generic, 20 xương), file nguồn `Mission_Assets/Mission_Assets.blend`, FBX và texture ở `02_Art/3D/NPC/Lumi`. Animator đổi clip bằng bool `IsTalking`, `IsFlying`. Chớp mắt bằng cách ép dẹt xương `Eye`, không có mí.
- `_Old_ChauAu` là bản model cũ, không còn dùng, xóa được.
- Thêm động tác: thêm state vào `Animation/NPC_Animator.controller`. Ba Override Controller `_Staff`, `_Tool`, `_Bow` chỉ đổi clip Idle.
- Mỗi NPC tối đa khoảng 10.000 tam giác, tính cả đồ cầm tay. Đầu dùng lưới của `CHR_BaseModel` (D:\Game_Dev\_Calamari), đã chỉnh tỉ lệ cho vừa rig.
- Mắt, mày, miệng là mesh riêng `*_Face`, ép LOD 0. Đừng bật LOD cho mesh này vì con ngươi sẽ vỡ.
- Đồ cầm tay là mesh rời trong prefab (ví dụ `NPC_Guard_Spear`), tắt object là bỏ đồ.
- Xóa NPC rồi chạy Setup Scene thì NPC mới là capsule, phải đặt lại prefab vào `Content/Model`.

## Lumi bay theo hero

`QuestCompanion` trên prefab `NPC_Lumi` cho Lumi bay bên phải hero đang điều khiển, tính theo hướng camera. Hero chạy thì phát `Lumi_Fly`, đứng yên thì `Lumi_Idle`. Khi `Dialogue.SpeakerId` là `LUMI` thì Lumi bay ra trước, quay mặt về camera và phát `Lumi_Talk`. Chỉnh chỗ đứng bằng **Follow Offset** và **Talk Offset** trong Inspector. Sát tường thì tự kéo lại gần hero, cách hero quá 12 m thì hiện ngay cạnh hero.

## Tự chạy

Bấm thẻ nhiệm vụ trên HUD thì hero chạy theo NavMesh tới mục tiêu, bấm lại, kéo joystick hoặc đánh thì dừng. Đường của map rẻ hơn đi trên cỏ (area `Road`), nên hero ưu tiên chạy trên đường.

`Walkways` là collider vô hình ở 4 chỗ hero không đi bộ qua được: cầu ra khỏi làng, bệ Rừng Thiêng, khe trước núi lửa (map chỉ có hình con đường, không có collider), cầu vào đấu trường Boss 2.

## Khác với tài liệu

| Tài liệu | Hiện tại |
|---|---|
| Element Break (Q003, SQ006) | Đánh trúng bằng đòn khắc hệ |
| Hạ 3 quái bằng Link Attack (Q002) | Hạ 3 quái bằng đòn khắc hệ |
| Hộ tống mầm cây 300 máu (SQ003) | Mang mầm cây về đền |
| Cutscene, camera pan, màn hình Demo Complete | Hộp thoại |
| Rotbark Brute ở VineRuins | Là `Elite_Stage1`, ở MirrorLake và CanopyHollow |
| Cinderhusk ở ObsidianRuins | Là `Boss_Fire`, ở LavaLakeOverlook. Trang nhật ký còn lại đặt ở ObsidianRuins |
| Rùa ôm hộp đồ nghề (SQ006) | Cua Kim tinh anh ở CrystalHollow |
| Khóa Skill, Ultimate, Switch, LockOn tới khi xong nhiệm vụ | Chỉ ghi cờ. Tài liệu lại yêu cầu dùng Ultimate trong Q001 và đổi nhân vật trong Q002 |
| Thưởng EXP, Vàng, vật phẩm | Cộng dồn trong save nhiệm vụ, chưa nối vào ví và túi đồ vì game chưa có |

Mục tiêu theo hệ được tính với mọi đòn nếu đội không có hero hệ đó, để nhiệm vụ không bị kẹt. Boss bị hạ trước khi có nhiệm vụ sẽ xuất hiện lại.
