# Khảo sát triệu hồi gacha của Crystal Legends

Ngày **01/12/2026, Asia/Saigon**. Phạm vi là hệ **Triệu hồi pháp trận** (`summon_circle`) trong bản client reverse đang có tại repository. Hệ này có năm loại pool, quay một hoặc mười lượt, nhận Hero nguyên thẻ hoặc đá hồn, bảo hiểm và lựa chọn Hero mong muốn. Kết quả được trả từ server trước khi client chạy animation mở thẻ.

Đây là khảo sát theo yêu cầu người dùng, chưa phải quyết định thiết kế hoặc lệnh triển khai gacha cho Zatod. [Design.md](../Design.md) tiếp tục giữ các quyết định hiện hành. Dữ liệu trích xuất, văn bản luật tiếng Trung đã giải mã và SHA256 của 35 file nguồn nằm tại [crystal-summon-source.json](reference/crystal-summon-source.json).

## Các loại triệu hồi

| Loại trong client | Vé và điều kiện | Cơ chế ghi trong client |
| --- | --- | --- |
| Hero thường (`normal`) | Vé 958; giá mua bổ sung 200 diamond/vé | Hero 1–3 sao hoặc đá hồn; bảo hiểm Hero và 3 sao; wishlist hai vị trí |
| Định mệnh (`destiny`) | Vé 20058; UI mở sau tổng 200 lượt normal + timely + beginner | Chọn một Hero trong danh sách nổi bật của tuần; bảo hiểm tối đa 60 lượt cho Hero đã chọn; phần thưởng phụ là vật phẩm |
| Giới hạn (`timely`) | Đồng hồ cát 20093; 200 diamond/vé khi mua bổ sung; lịch hoạt động do server cung cấp | Banner Hero mới, bảo hiểm 80 lượt và cơ chế trượt Hero mục tiêu thì lần 3 sao tiếp theo trúng; thưởng thêm sau 80 lượt đầu banner |
| Tân thủ (`beginner`, tab UI `newbie`) | Đồng hồ cát 20093; mô tả mở trong bảy ngày đầu tạo nhân vật | Chọn một Hero giới hạn cũ và không đổi sau xác nhận; bảo hiểm riêng, thưởng thêm sau 80 lượt |
| Tinh huy (`rise_star`, tab UI `riseStar`) | Vé 958; mô tả mở khi Player đạt Lv70; trạng thái hoạt động lấy từ server | Chọn một Hero 3 sao, không đổi sau xác nhận; bảo hiểm riêng và thưởng thêm sau 80 lượt |

Giá 200 diamond lấy từ config và luồng mua vé, không lấy `equip.Buy Price` vì các item vé có giá trường này bằng 0. Quay mười lượt dùng mười vé; không thấy giảm giá cho batch mười trong các handler đã đọc. Thiếu vé normal/timely/beginner/rise_star mở hộp mua số vé còn thiếu; destiny báo thiếu vé và hướng tới shop. Chưa xác nhận giá hoặc toàn bộ nguồn bán vé destiny.

**Sao trong gacha là sao khởi đầu của Hero, khác bậc trang bị Trắng/Xanh/Tím.** Nhận Hero 3 sao không có nghĩa nhận Hero bậc Tím.

Nguồn: `summonScene.lua:16–46,895–1066`; `summonManager.lua:109–155,425–461`; `SummonCircleConfig.lua`; `SummonDestinyConfig.lua`; các file luật trong mục Nguồn đối chiếu.

## Pool thường và tỷ lệ hiển thị

`SummonCircleGroup` có bảy nhóm. Ba nhóm Hero thường có **11 Hero 1 sao, 31 Hero 2 sao, 42 Hero 3 sao**, tổng **84 ID riêng biệt**. Ba nhóm đá hồn tương ứng có 11/31/42 dòng, cấu hình số lượng theo khoảng **1–3 đá**. Nhóm thứ bảy có bốn Hero 3 sao dùng cho cơ chế tân thủ. Mỗi dòng có `Online Time`; danh sách wishlist có lọc thời gian server. Số dòng config không phải bằng chứng mọi Hero luôn có mặt trong pool live.

Tỷ lệ công bố trực tiếp trong cửa sổ luật thường:

| Kết quả | Tỷ lệ hiển thị |
| --- | ---: |
| Hero 1 sao | 19,98% |
| Hero 2 sao | 4,39% |
| Hero 3 sao | 1,71% **có tính bảo hiểm** |
| Đá hồn Hero 1 sao | 56,44% |
| Đá hồn Hero 2 sao | 14,98% |
| Đá hồn Hero 3 sao | 2,50% |
| Tổng | 100,00% |

Không dùng 1,71% làm xác suất độc lập cố định cho từng lượt rồi cộng bảo hiểm lên trên: văn bản nguồn ghi rõ đã tính bảo hiểm. Các nhóm Hero thường không có cột trọng số từng Hero trong bảng này; chưa chứng minh cách server chia xác suất giữa các Hero hoặc phân phối số đá 1–3.

## Bảo hiểm và ưu đãi ban đầu

Luật normal hiển thị ba tầng:

1. Mỗi mười lượt chắc chắn nhận Hero nguyên thẻ. Client không cho biết chính xác server kiểm cửa sổ mười lượt cố định hay bộ đếm từ Hero gần nhất.
2. Trong tối đa 80 lượt có Hero 3 sao; khi ra 3 sao thì bộ đếm bảo hiểm về 80.
3. Trong mười lượt đầu có ít nhất một trong bốn Hero 3 sao: **Razor, Warlock, Windranger, Ursa**. Bốn ID trong nhóm 7 khớp mô tả này.

Config normal còn có `Hero3 Weight Grow Start=55`, `Hero3 Weight Grow Range=2400`, `New Player Period=50`, `New Player Welfare=7`, `New Player Protect=800`, `New Player Min=1`, `New Player Max=2`. Chúng gợi ý có tăng trọng số và chính sách tân thủ phía server, nhưng chưa đủ để dựng công thức soft pity, thứ tự ưu tiên bảo hiểm hoặc khẳng định lượt thứ 7 cố định nhận Hero.

Nguồn: `summonRuleTips.lua:136`; `SummonCircleConfig.lua`; `SummonCircleGroup` nhóm 7; UI đếm bảo hiểm ở `summonScene.lua:833–850`.

## Wishlist

Sau **50 lượt normal**, mở hai vị trí wishlist. Người chơi chọn Hero trong nhóm 3 sao đã tới `Online Time`.

Theo luật UI, khi lượt quay đã rơi vào nhóm Hero 3 sao, mỗi Hero wishlist chiếm **35%** cơ hội; chọn hai Hero thì tổng phần của hai lựa chọn là **70%**. Tổng xác suất nhận Hero 3 sao không đổi. Không hiểu thành mỗi lượt có 35% nhận Hero chọn hoặc tăng thêm 35 điểm phần trăm vào tỷ lệ 3 sao.

Trong mỗi tuần, khi nhận được Hero wishlist lần đầu, hiệu lực tăng tỷ lệ của vị trí đó hết; làm mới vào **thứ Hai lúc 05:00 theo lịch server**. Reply open-panel có `_wish_list` và từng vị trí có trạng thái `_succeeded`; client cập nhật trạng thái từ kết quả nhận về. Không tự quy giờ này sang múi giờ Zatod.

Nguồn: `summonManager.lua:19–84,158–197`; `summonWishWindow.lua:88–100`; `summonRuleTips.lua:136`; `common.proto` cấu trúc wish.

## Hero trùng và vật phẩm kèm theo

Hero chưa sở hữu được cập nhật từ cấu trúc Hero server trả về. Hero đã sở hữu được đổi thành **đá hồn của chính Hero đó** theo **sao khởi đầu**, không theo sao hiện tại của bản sở hữu:

| Sao khởi đầu | Đá khi trùng một thẻ |
| --- | ---: |
| 1 sao | 10 |
| 2 sao | 30 |
| 3 sao | 80 |

Reply có `_smash_idx` để chỉ các vị trí kết quả chuyển thành đá; client dùng `HeroStars.Convert Fragments` và `readhero.getStoneid`. Không có việc tạo một bản Hero sở hữu thứ hai trong flow đã đọc.

Ngoài kết quả quay, client cộng **một EXP Salve, item 218, 300 EXP/lượt** ở normal/timely/beginner/rise_star. Destiny cộng **một EXP Burger, item 440, 7.500 EXP/lượt**. UI diễn đạt như mua đồ EXP và nhận quà tặng; đây vẫn là cách hiển thị của hệ gacha, không phải chứng minh chính sách cửa hàng backend.

Đá hồn có thể dùng để chiêu mộ Hero chưa có hoặc nâng sao. `HeroStars` cấu hình ngưỡng chiêu mộ theo sao khởi đầu là 10/30/80 và chi phí vàng 1.000/50.000/200.000; nâng từ 1→2→3→4→5 sao lần lượt cần 30/80/200/360 đá và 35.000/120.000/300.000/800.000 vàng. Nhận Hero nguyên thẻ và ghép Hero từ đá là hai luồng khác nhau; không tự áp phí chiêu mộ bằng đá cho một thẻ Hero quay được.

Nguồn: `summonManager.lua:97–107,158–278,312–414,634–635`; `HeroStars.lua`; `equip.lua` item 218/440; `ui/readhero.lua:1644`.

## Banner giới hạn và tân thủ

Luật timely mô tả tối đa 80 lượt có Hero 3 sao, trong đó **50%** là Hero banner; nếu trượt thì Hero 3 sao tiếp theo chắc chắn là Hero banner. Trong mỗi banner, đủ 80 lượt đầu còn được nhận thêm một thẻ Hero banner; đã có Hero thì đổi 80 đá.

Bộ đếm chưa ra 3 sao và trạng thái chưa ra Hero banner **được giữ qua các banner timely**, còn tiến độ nhận thưởng thêm 80 lượt **reset theo banner**. Theo mô tả, Hero mới vào pool thường/định mệnh ở phiên bản sau. Chưa có backend để xác minh quá trình chuyển phiên bản.

Newbie mở bảy ngày đầu, chọn Hero giới hạn cũ trong danh sách cho phép, loại trừ banner hiện tại và ngay trước đó theo mô tả. Chọn xong không đổi. Bộ đếm newbie độc lập với timely. `SummonBeginner` hiện có 17 dòng Hero theo lịch phát hành, nhưng danh sách hot và end-time thực tế do server trả về.

Rise-star dùng vé thường, có 16 dòng trong `SummonRiseStar`, mô tả mở ở Lv70. Bộ đếm tách khỏi các hệ khác. Cơ chế mô tả tương tự newbie: mục tiêu đã chọn, tối đa 80 lượt cho 3 sao, trượt thì lần 3 sao tiếp theo trúng, thưởng thêm ở 80 lượt đầu.

**Chênh lệch chưa giải quyết:** luật newbie và rise-star ghi tỷ lệ Hero mục tiêu là **50%**, nhưng `SummonCircleConfig.Beginner UP Prob` và `RiseStar UP Prob` đều bằng **0,6**. Không chọn một bên làm tỷ lệ backend đã xác nhận. Timely có luật 50%, nhưng không thấy key `Timely UP Prob` trong bảng config này.

Nguồn: `summonTimelyRule.lua:126`; `summonNewbieRule.lua:126`; `riseStar/summonRiseStarConfirmWin.lua:5,78`; `summonScene.lua:1580–1590`; `SummonBeginner.lua`; `SummonRiseStar.lua`.

## Triệu hồi định mệnh

UI mở destiny khi normal + timely + beginner đạt **200 lượt**. Văn bản luật chỉ ghi normal/timely; đây là một khác biệt nữa giữa mô tả và code UI. Không tính rise-star trong phép cộng mở khóa ở code đã đọc.

Người chơi chọn một Hero trong danh sách `HotHero` của tuần. Luật ghi danh sách thay thứ Hai 05:00, quay vòng trong sáu tuần. Code chọn batch bằng thời gian server; không tự dùng tuần lịch của máy client để quyết định batch.

Mỗi tối đa **60 lượt** có ít nhất một kết quả Hero mục tiêu. Khi kết quả là Hero: chọn Hero khởi đầu 3 sao nhận một thẻ, 2 sao nhận ba thẻ, 1 sao nhận chín thẻ. Thẻ trùng chuyển đá theo tỷ lệ 10/30/80. Cơ chế số lượng này còn có xử lý riêng trong `handleDestinySummon`, không đơn thuần dùng `_smash_idx` của normal.

`SummonDestiny` có bảy nhóm phần thưởng, trọng số và `Show chance` riêng. Nhóm Hero hiển thị **2,427%**; scene làm tròn thành **2,4%**. Không lấy bảng tỷ lệ normal được chép trong `summonDestinyRule.strPage1` làm tỷ lệ destiny: nút luật destiny chỉ mở `strPage2`, còn xác suất cạnh item trên scene lấy `SummonDestiny.Show chance`. Tỷ lệ hiển thị này cũng không bằng phép chia trọng số Hero 800 cho tổng trọng số 110.800; không tái dựng thuật toán server từ hai con số đó.

Config destiny có mốc tăng trọng số 40, khoảng tăng 2.400 và ngưỡng bảo hiểm 60; công thức tăng và việc giữ/reset khi thay Hero/đổi tuần chưa được xác minh.

Nguồn: `summonScene.lua:658–707,933–951,1532–1544`; `summonManager.lua:200–247`; `summonDestinyWindow.lua:27–55,343–347`; `summonDestinyRule.lua:126`; `SummonDestiny*.lua`; `HotHero.lua`.

## Giao tiếp server và trình diễn

Mở màn hình gửi `open_panel`; server trả wishlist, bộ đếm, Hero đang chọn, lịch kết thúc và danh sách hot. Quay gửi **loại pool + số lượt**, không gửi Hero kết quả. Reply chứa phần thưởng, Hero được nhận, các vị trí đổi đá, số vé còn lại và bảo hiểm. Client xử lý reply rồi mới chọn màu FX, chạy pháp trận, lật thẻ và mở bảng kết quả.

Các thao tác khác gồm lưu wishlist/chọn Hero, mua vé, xem lịch sử, nhận thưởng mốc. Lịch sử có thời gian và reward; UI mô tả tối đa **200 bản ghi/pool**. Animation có bỏ qua và nút quay tiếp 1/10 lần. Các asset được tham chiếu gồm nền `summon_bg.jpg`, `summon_bg1.jpg`, FX `eff_UI_SummonCircle_OpenCard`, `eff_UI_SummonDestiny_OpenCard`, `eff_UI_SummonTimely_OpenCard`, `eff_UI_SummonBeginner_OpenCard`, `eff_UI_RiseStar_OpenCard` và các biến thể màu/lật thẻ.

Luồng này xác nhận kết quả đến từ server theo hợp đồng client. Chưa có code backend để chứng minh RNG, chống gửi lặp, giao dịch lưu thưởng/tiêu vé, xử lý timeout hoặc định dạng lưu bộ đếm. Không biến cách client dự đoán số dư thành quyền quyết định của client Zatod.

Nguồn: `summonNetwork.lua:23–57`; `up.proto:3493–3528`; `down.proto:6036–6110`; `summonScene.lua:1179–1269,1428–1528`; `summonRewardsWindow.lua`; `summonRecordWin.lua:33–64`.

## Liên hệ với Zatod hiện tại

Zatod đã có kho GUID, Soulstones Recruit/Star-Up, Hero sở hữu và persistence D39; có thể dùng các hệ đó làm đầu nhận thưởng. Pool PvP miễn phí D34 là dữ liệu riêng, không tự trở thành pool gacha hoặc quyền sở hữu.

Đối chiếu `SourceUnitId`: trong **84 Hero** của ba pool Crystal thường, **65 Hero có definition ở Zatod**, **19 Hero chưa có**. Một definition trong tổng 66 Hero Zatod không thuộc pool Crystal thường. Việc có definition chưa tự chứng minh đã đủ điều kiện mở bán/chiêu mộ ở mọi mode. Danh sách thiếu nằm trong JSON trích xuất. Không nhập nguyên pool 84 nếu chưa xử lý dependency nội dung.

Các điểm cần chốt khi bàn phase: pool Hero sở hữu ban đầu; vé/tiền và nguồn nhận; có giữ bảo hiểm/wishlist và ưu đãi tân thủ hay không; quy đổi trùng; phạm vi banner; trạng thái cần lưu cùng Player. Chọn tỷ lệ hiển thị và thuật toán quay tương ứng sau khi giải quyết các chênh lệch nguồn; không sao chép tỷ lệ đã gồm bảo hiểm thành tỷ lệ cơ sở.

**Hướng đề xuất để bàn:** triển khai pool thường 1/10 lượt trước, nhận Hero/đá trùng, bảo hiểm, lịch sử và lưu server; xem xét wishlist rồi mới thêm lịch banner/định mệnh. Đây chưa là phạm vi được duyệt. Không thêm code/config runtime, scene, asset hoặc build trong lượt khảo sát này.

## Nguồn đối chiếu và kiểm tra

Gốc Lua: `Crystal Legend/recovered/scripts/lua/com.farlightgames.dgame.gp.apac/assets/remake/data/`; gốc protocol tương ứng dưới `recovered/scripts/protobuf_utf8/`.

| Nguồn | Nội dung |
| --- | --- |
| [SummonCircleConfig.lua](../Crystal%20Legend/recovered/scripts/lua/com.farlightgames.dgame.gp.apac/assets/remake/data/SummonCircleConfig.lua) và [SummonCircleGroup.lua](../Crystal%20Legend/recovered/scripts/lua/com.farlightgames.dgame.gp.apac/assets/remake/data/SummonCircleGroup.lua) | Vé, giá, ngưỡng, pool và lượng đá |
| [summonRuleTips.lua](../Crystal%20Legend/recovered/scripts/lua/com.farlightgames.dgame.gp.apac/assets/remake/data/ui_new/modules/summon/summonRuleTips.lua) | Tỷ lệ normal, bảo hiểm, wishlist, Hero trùng |
| [summonManager.lua](../Crystal%20Legend/recovered/scripts/lua/com.farlightgames.dgame.gp.apac/assets/remake/data/ui_new/modules/summon/summonManager.lua) | Xử lý dữ liệu server, Hero/đá/EXP và trạng thái |
| [summonScene.lua](../Crystal%20Legend/recovered/scripts/lua/com.farlightgames.dgame.gp.apac/assets/remake/data/ui_new/modules/summon/summonScene.lua) | Quay 1/10, mua vé, gate, animation, lịch sử |
| [up.proto](../Crystal%20Legend/recovered/scripts/protobuf_utf8/com.farlightgames.dgame.gp.apac/assets/remake/data/up.proto) và [down.proto](../Crystal%20Legend/recovered/scripts/protobuf_utf8/com.farlightgames.dgame.gp.apac/assets/remake/data/down.proto) | Request/reply thực tế của hệ triệu hồi |
| [HeroStars.lua](../Crystal%20Legend/recovered/scripts/lua/com.farlightgames.dgame.gp.apac/assets/remake/data/HeroStars.lua) | Chiêu mộ, nâng sao và quy đổi trùng |
| [Triển khai Inventory Zatod](zatod-inventory-implementation.md) | Recruit/Star-Up đã có; gacha là tính năng mới |

Đã parse bảng dữ liệu mà không thực thi Lua, giải mã chuỗi escape UTF-8, kiểm tổng tỷ lệ 100%, sao của các pool, quy đổi `HeroStars`, đối chiếu roster và kiểm SHA256 nguồn. Bản JSON trích xuất đi theo Git; script kiểm local ở `Artifacts/CrystalSummonReview_20261201/audit.py` không phải đầu vào bắt buộc cho phase triển khai.

Source client có nút mở [trang công bố xác suất chính thức](https://d-jp.farlightgames.com/probability/), nhưng công cụ web không truy cập được ngày 01/12/2026; không dùng trang này để xác nhận tỷ lệ live. Kết luận ở trên dựa vào snapshot reverse, chưa chạy APK Crystal hoặc kiểm backend live.
