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

## Thay capsule bằng model

Mở `02_Prefabs/NPC/NPC_Capsule.prefab` hoặc NPC trong scene, thay object con `Content/Model`. Giữ `IconAnchor` và `NameLabel`.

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
