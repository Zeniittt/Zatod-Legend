# D41 Trạng thái triển khai triệu hồi Thường

Ngày01/12/2026. **Đã triển khai và kiểm trong Unity Editor**, chưa đóng gói hoặc chạy thiết bị thật.

Core/model/server/client/GameEditor/UI và asset runtime có trong working tree. Chưa commit/push. Vào game bằng shortcut **Summon** bên cạnh Inventory; sửa pool tại **GameEditor → Summon**.

## Mặc định triển khai có thể balance

- Pool65Hero thuộc poolThường Crystal và đã có definition; loại19Hero chưa có, không thêm av ngoài pool nguồn. Mỗi Hero weight100 trong nhóm; pool/trọng số chỉnh ở GameEditor.
- Base category weights Hero1/2/3, Stone1/2/3:19980/4390/800/56440/14980/2500; tổng99090. Đây là tỷ lệ cơ sở Zatod trước bảo hiểm, không phải chép1,71% hiệu dụng của Crystal thành xác suất raw. Mẫu100kdraw:20,340/4,531/1,690/56,105/14,728/2,606%; không phải bảo đảm phân phối chính xác hoặc tỷ lệ backend Crystal.
- Ưu tiên khi chạm mốc: ưu đãi đầu là thẻ3sao trong bộ bốn; sau đó hard80; sau đó bảo hiểmHero10 nếu chưa có. Một kết quả thỏa các điều kiện liên quan, không cấp thêm thẻ trùng mốc. Nếu đã trúng một trong bộ bốn trước lượt10 thì ưu đãi đã hoàn tất.
- Wishlist reset thứHai05:00 UTC+7, offset/giờ config chỉnh được; giữ lựa chọn, reset hiệu lực. Mỗi lựa chọn đang hoạt động chiếm35% trong nhóm thẻ3sao; nhóm itemđá không chịu wishlist. Đá1–3 phân phối đều mặc định; thẻtrùng10/30/80 theoInitialStars qua ConvertStones riêng.
- Không cấp Diamond/vé tự động; account cũ/bổ sung tài nguyên mặc định0, không thêm nguồn thu/IAP. Mua và quay là hai giao dịch riêng; thiếu vé mở mua phần thiếu, mua xong người dùng quay.
- Receipt bền ởPlayer; UI lịch sử200kết quả, snapshot chỉ mang phần lịch sử cần cùng receipt retry được yêu cầu. Không xóa ledger vì cắt UIhistory.

Các mặc định này là cách triển khai trong phạm vi người dùng giao, không gọi là backend Crystal đã reverse đầy đủ. Config/nguồn/Owned/replay không bị dùng làm fixture tài khoản thật.

## Kiểm và bằng chứng

| Kiểm | Kết quả |
| --- | --- |
| SummonChecks | PASS110.029 checks, gồm100.000 draw seed117; maxgap3sao80, mỗi block10 có Hero; rollback, duplicate, legacy migration, config-change retry, Campaign guard |
| CrystalChecks / HeroChecks | PASS8.054 assertions +3.017 combat checks và112 Hero checks |
| D39 persistence | PASS36 checks |
| GameEditor / texture | PASS393 checks; sửa weight/save/đọc lại/khôi phục file;128Sprite, mobile overrides,6timeline đúng hệ tọa độ UI |
| TCP thật / JsonUtility | PASS23 checks: buy/x1/x10/wish, restart, GUID, receipt ngoài200history, mất reply sau commit, lỗi persist, PvP guard;292draw trong fixture chính |
| UI flow | PASS13 checks: đổi account, reply muộn không lọt sang tab trống, hết giao dịch dọn notice, raycast7nút |
| Responsive | PASS4profile:1792×828,1600×900,2436×1125,1600×1200;52corner checks/profile và mô phỏng safe area |

Restore/manifest trước thay đổi: Artifacts/D41Checks/before.zip và before-manifest.json. Core: Tests/SummonChecks, Artifacts/D41Checks/core.json. Native import: scripts/Import-ZatodAtlases.py --new-resource và Artifacts/D41Checks/atlas-export.json (6resource,18action,2.442frame). Source UI: Resources/Zatod/UI/Summon/source-manifest.txt, ảnh gốc docs/reference/d41-summon-ui/reference.png. Harness tái chạy có trong Tests/Unity/D41Checks.cs, D41Editor.cs, D41Layout.cs, D41UiFlow.cs; không phụ thuộc tài khoản thật.

UI được chụp và đọc lại hai lượt sau khi sửa native scale/CanvasRenderer; các ảnh chính/4:3/wishlist/placeholder đã được xem trực tiếp. Bằng chứng local: Artifacts/D41Checks/layout-final-2/{layout.json,normal-1792x828.png,normal-2436x1125.png,wishlist.png,history.png,placeholder.png,safe-area.png}; TCP ở unity-final-2/unity.json. Artifact bị Git ignore, không coi đã chuyển sang clone khác; source/runtime assets/metas và harness là phần bàn giao.

Unity được mở riêng headless trên đúng project, không điều khiển Editor TreasureHunter. Compile cuối không lỗi; lượt chơi cuối không có runtime error. Lịch sử Console vẫn giữ lỗi compile/probe và7lỗi của helper dọn GameView: RemoveCustomSize nhận index tuyệt đối, không phải index tương đối của customsize. Helper đã sửa và chạy lại, không còn size D41 hoặc lỗi mới sau cursor397. Có cảnh báo Mirror thay handler khi harness đăng nhập/khởi động lại nhiều lần trong cùng process; không sửa Mirror hoặc xóa Console để che cảnh báo. Không xác nhận đã nghe âm thanh trên thiết bị: cue/clip/đường chạy native đã có, headless chỉ kiểm nguồn và luồng. Build Windows/Android/iOS và thiết bị chưa chạy theo D37.

## Tái chạy và vận hành

- Chạy `dotnet run --project Tests/SummonChecks/SummonChecks.csproj` từ repo root; môi trường này restore dùng NuGet.Config offline kèm project, không cần package ngoài.
- Mở ZatodPrototype scene, Play Mode khi chưa kết nối; chạy D41Checks.Arm với một child directory **mới** trong Artifacts/D41Checks. Harness dùng TCP17941 và PlayerDatabase riêng ở thư mục đó. Đợi READY, chạy D41Layout.Suite/D41UiFlow.Run để kiểm UI; tạo file `finish` trong fixture, đợi PASS rồi dừng Play Mode. Chạy D41Layout.Cleanup để bỏ các GameView size do test thêm.
- D41Editor.Run dùng Edit Mode, không có GameEditor draft người dùng đang sửa; tự giữ và khôi phục bytes Summon.txt sau test lưu pool.
- Pool/server config được nạp khi khởi động server; build client/server phải cùng config key cho giao dịch mới. Receipt đã commit vẫn retry được sau khi config thay đổi.
- Ledger receipt được giữ bền trong Player, lịch sử UI giới hạn200kết quả. Khi vận hành nhiều tài khoản/lượt quay cần theo dõi kích thước database; không cắt ledger để dọn lịch sử vì sẽ phá dedup.
- Không tự cấp Diamond/vé. Account cũ bắt đầu0 và có state mới, giữ toàn bộ progress. Có thể balance pool/giá trong GameEditor; việc chọn nguồn kiếm Diamond/vé hoặc build/cài thiết bị là công việc tiếp theo khi người dùng giao.
