# Đối chiếu triệu hồi Thường với model Zatod

**Mốc tài liệu:** đây là phân tích trước implement. Người dùng đã giao thực thi tiếp cùng ngày; quyết định hiện hành ở Design D41 và trạng thái triển khai tại [bàn giao D41](zatod-normal-summon-implementation.md). Các cột “model hiện tại/chưa có” bên dưới mô tả thời điểm khảo sát.

Ngày **01/12/2026, Asia/Saigon**. Theo [Design D41](../Design.md), phase trước mắt chỉ xét loại Thường, pool chỉnh trong GameEditor, thêm Diamond/vé và giữ wishlist. Đây là khảo sát để bàn thiết kế, chưa là phase-plan được duyệt hoặc lệnh triển khai. Nguồn Crystal tại [crystal-summon-review.md](crystal-summon-review.md), dữ liệu trích xuất tại [crystal-summon-source.json](reference/crystal-summon-source.json).

**Bổ sung UI đã chốt:** chuẩn bị tab cả năm loại theo ảnh Common Portal; tab ngoài Thường vẫn chọn được nhưng phần nội dung trống, không giao dịch. Kiểm asset và đặc tả tại [zatod-summon-assets-review.md](zatod-summon-assets-review.md). Đây là chuẩn bị trước implement, chưa có UI runtime mới.

## Những phần đã có và phần cần bổ sung

| Thành phần | Model hiện tại | Lưu ý cho gacha Thường |
| --- | --- | --- |
| Hero sở hữu | CharacterData.HeroDesk; HeroData có GUID/definition/level/sao/bậc/skill/đồ | Dùng lại, không tạo bảng sở hữu gacha song song |
| Sao khởi đầu và đá liên kết | HeroDefinition.InitialStars/SoulstoneItemId | Đủ để xác định sao Hero mới và loại đá khi trùng |
| Recruit/Star-Up | InventoryCatalog.Stone/ExecuteInventory | Đây là luồng tiêu đá/vàng; không dùng nguyên giao dịch này để cấp Hero nguyên thẻ |
| Quy đổi trùng | StarRuleDefinition có SummonStones/UpgradeStones và phí vàng | Chưa có ConvertStones riêng; nên thêm field rõ nghĩa như nguồn Crystal |
| Kho/UI stack | Mỗi ItemData một GUID, stack chỉ là projection | Vé/đá/EXP giữ GUID thực, không thêm số dư Quantity song song |
| Tiền tệ | CurrencyType chỉ có Gold=0; helper chỉ xử lý Gold | Chưa có Diamond và giao dịch mua vé tương ứng |
| Gacha progress | Chưa có state trong CharacterData | Cần tổng lượt/bảo hiểm/ưu đãi đầu và wishlist nếu chọn làm |
| Receipt | ItemOperationReceipt có một HeroId và danh sách item | Chưa đủ kết quả x10 có nhiều Hero/chuyển đá theo thứ tự |
| Persistence | D39 lưu chung datas.json, atomic replace/backup và working copy tách commit | Nối state/receipt/rollback vào store chung |

## Pool cần danh sách riêng

| Sao khởi đầu | Crystal | Đã có definition Zatod |
| --- | ---: | ---: |
| 1 sao | 11 | 11 |
| 2 sao | 31 | 25 |
| 3 sao | 42 | 29 |
| Tổng | 84 | 65 |

InitialStars của65 Hero trùng khớp source. Tổng66 definition Zatod còn có `av`/source36 ngoài ba nhóm pool thường Crystal. Bốn Hero ưu đãi mười lượt đầu Razor/Ursa/WR/WL đều đã có.

Đã chốt pool tùy chỉnh trong GameEditor. Khai báo bằng ID Zatod, kiểm dependency Hero/đá/art/skill/rank. Không tự lấy toàn bộ Heroes hoặc AvailableInFreePvp: definition có thể phục vụ encounter; pool40 free PvP không phải danh sách gacha sở hữu đã duyệt. Nếu dùng trước65 Hero, giữ xác suất nhóm và phân bổ bên trong nhóm là lựa chọn của Zatod cần chốt; không random vào entry thiếu rồi tự reroll. Trọng số từng Hero trong backend Crystal chưa được xác minh.

## Tạo Hero và xử lý trùng trong batch mười

HeroCatalog.CreateHero tạo level1, Exp0, bậc StartingRankId và skill theo InitialLevel, nhưng Stars giữ mặc định **1** từ HeroData. Luồng Recruit hiện gán InitialStars riêng sau khi tạo; gacha phải làm tương ứng. Không tự đổi factory toàn cục khi chưa rà caller lịch sử.

Hero nguyên thẻ nên có GUID mới, level1, sao khởi đầu, bậc bắt đầu, không đồ/hấp thụ, skill theo rule khởi tạo. Không áp phí Recruit bằng đá/vàng; không tự đưa vào Formation hoặc dùng preset PvP Lv60/Tím.

Trùng Hero kiểm theo HeroDefinitionId, giữ nguyên GUID/level/sao/đồ/skill cũ và cộng đá theo **InitialStars**, không theo sao sở hữu hiện tại. Crystal có Convert Fragments10/30/80. SummonStones đang cùng giá trị chỉ là trùng số; đổi ngưỡng Recruit không nên tự thay thưởng trùng. Nên bổ sung ConvertStones riêng, chỉnh được trong GameEditor theo D07/D31. Source vẫn đổi đá khi Hero đã max sao; không tự đổi phần dư sang Gold.

Batch x10 phải xử lý tuần tự: ban đầu chưa có Razor, lần đầu tạo Hero, lần sau cùng batch đổi80 đá. Không kiểm cả mười kết quả chỉ dựa HeroDesk trước quay. Giữ thứ tự và loại kết quả gốc cùng lượng đá thực nhận để UI giải thích.

Bind hiện chặn trùng HeroInstanceId, không chặn hai instance cùng definition; planner Soulstones dùng SingleOrDefault theo definition. Đường gacha phải chủ động giữ một Hero/definition theo cơ chế Crystal. Đây là lưu ý đường mới, chưa là lỗi gacha đã tái hiện.

## Vé và tiền tệ

Items hiện có exp_salve, chưa có vé triệu hồi. Có thể thêm vé như item tiêu hao, stack UI theo D12 và tiêu GUID thực. Nếu giữ quà Crystal, mỗi lượt cộng một EXP Salve300EXP đã có sẵn.

Giữ mua vé200Diamond cần thêm currency/số dư/helper/validation/snapshot/UI và nguồn cấp. CurrencyType.Gold=0 đã serialize; chỉ append currency mới, không đổi số Gold hoặc dùng Id legacy để lách một currency khác có Type=Gold. EconomyCheckpoint đã copy mọi Currency nhưng chưa tự cung cấp giao dịch mới.

Người dùng đã chọn thêm Diamond và vé trong phase này. Giá vé đã chốt theo Crystal:200Diamond/vé, một vé/lượt, x10 dùng10vé. Nguồn nhận, cấp mới/account cũ và UX mua vé còn cần cụ thể hóa; không tự thêm quest/shop/drop/recharge hoặc đổi giá200Diamond thành200Gold.

## Bảo hiểm hiện hành đã chốt cho Zatod

### Chu kỳ Hero0 đến10

Bộ đếm tiến từ0 đến10, xử lý lượt thứ10 rồi trở về0 cho chu kỳ tiếp. Không hiển thị hoặc lưu bộ đếm bảo hiểm tăng thành11–20. Mỗi chu kỳ bảo đảm ít nhất một thẻ Hero. Hero xuất hiện sớm được đánh dấu nhưng chu kỳ vẫn tiếp tục đến10; không reset sớm theo lần có Hero gần nhất.

X1/x10 dùng cùng tiến trình từng lượt. Ví dụ bộ đếm đang8, xử lý thêm10 lượt thì hai lượt tới mốc10 rồi reset0, tám lượt còn lại làm bộ đếm lên8 của chu kỳ mới. Không chuyển số Hero dư thành quyền nhận thưởng chu kỳ sau. Đây là cách xử lý lượt tuần tự theo chu kỳ, không phải một chuỗi đánh số bảo hiểm tăng mãi.

| Field minh họa | Tác dụng | Reset |
| --- | --- | --- |
| TenDrawCount | Đã xử lý bao nhiêu lượt trong chu kỳ0→10 hiện tại | Xử lý mốc10 rồi về0 |
| TenDrawHasHero | Chu kỳ hiện tại đã có thẻ Hero chưa; Hero1/2/3sao đều là thẻ Hero | Vềfalse cùng lúc bộ đếm về0 |

Ví dụ lượt thứ3 đã ra Hero: count3/true, rồi count4..9 vẫntrue; khi xử lý lượt10 không cần thêm Hero chỉ vì bảo hiểm10 nếu chu kỳ đã đủ điều kiện. Kết thúc chu kỳ về0/false. Nếu trước lượt10 là9/false thì lượt10 phải bảo đảm thẻ Hero, sau đó cũng về0/false. Hero3 do bảo hiểm80 hoặc ưu đãi đầu cũng đáp ứng điều kiện thẻ Hero của chu kỳ.

DrawsInCurrentTen/CurrentTenHasHero trong giải thích trước được diễn đạt lại bằng hai field trên để đúng cách gọi0→10 của người dùng. DrawsSinceLastHero không dùng cho cơ chế này. Có thể tính count từ TotalSummons%10 thay vì lưu trùng, nhưng không giữ hai nguồn số đếm độc lập. Đây là lựa chọn schema kỹ thuật, chưa có code.

### Chỉ giữ hard pity Hero3sao

**Bỏ soft pity**: không tăng xác suất3sao vì đã quay lâu. Xác suất cơ sở không tăng theo số lượt chưa trúng; các quy tắc bảo hiểm/ưu đãi vẫn can thiệp ở mốc tương ứng. Giữ tối đa80 lượt chưa có thẻ Hero3sao: có thể trúng sớm; khi có thẻ3sao thì chu kỳ80 về0. Nếu đã79 lượt chưa có thẻ3sao, lượt tiếp phải có. Hero3 trùng đổi đá vẫn là kết quả thẻHero3, khác với quay ra item đá hồn3sao.

DrawsSinceLastThreeStar phục vụ chu kỳ này. Ví dụ17 nghĩa đã qua17 lượt chưa có3sao kể từ kết quả gần nhất, còn tối đa63 lượt nếu dùng ngưỡng80. Không dùng mốc55/Range2400 của source để tăng trọng số trong Zatod.

Bảo hiểm80 bảo đảm Hero3 trong pool Thường, không mặc định wishlist. Khi hai lựa chọn wishlist còn hiệu lực, mỗi lựa chọn chiếm35% trong nhóm kết quả3sao, tổng70%; phần còn lại có thể ra Hero khác. Hero có thể trúng tự nhiên sớm, không chỉ đúng lượt80.

Giữ ưu đãi mười lượt đầu: một trong Razor/Ursa/WR/WL. Thứ tự ưu tiên giữa ưu đãi/bảo hiểm khi trùng mốc, xác suất cơ sở, lượng đá1–3 và trọng số từng Hero còn cần cụ thể hóa. Tỷ lệ Crystal Hero3 hiển thị1,71% đã gồm hệ bảo hiểm của nguồn; không dùng làm raw roll rate của hệ mới đã bỏ soft pity. Cần kiểm phân phối của thuật toán cuối và công bố tỷ lệ tương ứng.

## State và các field còn lại

NormalSummonState là object gom tiến trình Thường trong CharacterData, không tạo bản Hero/Inventory thứ hai. Ví dụ nó chứa tổng lượt, trạng thái chu kỳ10, bộ đếm80, ưu đãi đầu, hai vị trí wishlist và kỳ tuần. Diamond ởCurrencies, vé/đá/EXP ởInventory, Hero ởHeroDesk.

| Field | Tác dụng |
| --- | --- |
| TotalSummons | Tổng lượt đã commit, vẫn tăng để mở wishlist/thống kê; khác TenDrawCount reset sau10 |
| FirstTenRewardGranted | Ưu đãi đầu đã hoàn tất, không nhận lại mỗi login |
| WishSlots | Danh sách hai vị trí; mỗi vị trí giữ HeroDefinitionId và UsedThisWeek |
| HeroDefinitionId trong slot | Loại Hero mong muốn, không phải GUID Hero đã sở hữu |
| UsedThisWeek trong slot | Đã đạt trong kỳ và hết hiệu lực tăng tỷ lệ, khóa đổi vị trí trong kỳ |
| WishWeekKey | Kỳ server của các cờ wishlist, giúp offline qua tuần vẫn làm mới đúng một lần |
| History | Thời gian/thứ tự/kết quả gốc/chuyển đá/thưởng thực |
| OperationId | Mã một yêu cầu mua/quay; retry không thực hiện lần nữa |
| Receipt.PoolId/ConfigVersion | Pool/phiên bản tại thời điểm thực hiện, không tính lại kết quả cũ khi chỉnh config |
| Receipt.Count | Request1/10, chặn đổi payload cùng mã |
| Receipt.Cost | Chi phí thực đã tiêu và GUID vé theo loại giao dịch |
| Receipt.Results | Danh sách kết quả có thứ tự, Hero/GUID mới/đá quy đổi/vật phẩm kèm |
| Revision | Phiên bản Player đã có, tăng sau commit để đồng bộ, không phải số lượt/level |

Đề xuất schema cụ thể vẫn ở tài liệu, chưa triển khai. Người dùng đã đồng ý nguyên tắc field còn lại và giao dịch/mất mạng. Account cũ bắt đầu bộ đếm0 một lần, giữ toàn bộ progress; cấp vé/Diamond/nguồn nhận còn cần chốt. Không suy số lượt từ lượng Hero/đá.

## Wishlist và kỳ tuần

Giữ wishlist của Thường.50 lượt đầu chưa có hiệu lực; hoàn tất lượt50 mở chọn, sau khi lưu lựa chọn các lượt tiếp theo hưởng hiệu lực. Trước đó vẫn ra tự nhiên những Hero trong pool. Tuần mới không yêu cầu mở lại50 lượt, không reset TotalSummons hoặc ưu đãi đầu.

Mỗi slot hết hiệu lực sau lần ra Hero đó đầu kỳ. Source client đánh dấu đạt trước khi đổi thẻ trùng thành đá; nhận item đá riêng không đánh dấu. Hero hết hiệu lực không bị xóa khỏi pool tự nhiên. Giữ hai lựa chọn Hero khi sang tuần, làm mới UsedThisWeek theo kỳ; không reset Hero/kho/bảo hiểm80 theo tuần. Lịch tham khảo Crystal thứHai05:00 server, múi giờ cụ thể của Zatod còn cần định nghĩa.

Server kiểm Hero thuộc pool3sao, không trùng hai slot, không cho client tự làm mới slot đã đạt. Áp kết quả theo thứ tự trongx10. Đổi pool không tự cấp lại hiệu lực đã dùng; xử lý Hero bị gỡ khỏi pool cần rõ khi làm GameEditor. Filter STR/AGI/INT nguồn thay theo model D05, không đưa các thuộc tính đó trở lại.

## Lưu giao dịch và bảo toàn dữ liệu

Tiêu vé/tiền, cấp Hero/đá/EXP, bộ đếm, lịch sử và receipt commit chung. X10 thành công toàn bộ hoặc không gì cả. Lỗi ghi rollback cả HeroDesk/Inventory/state mới, không chỉ dựa EconomyCheckpoint hiện có. Retry đúng OperationId trả kết quả đã commit, không random/trừ/tăng Revision thêm, kể cả config đã đổi; payload khác cùngID bị từ chối. Cắt lịch sử200 dòng không mở lại request cũ. Disconnect hoặc skip animation sau commit không mất thưởng hoặc hoàn vé.

Crystal mua vé và quay là hai request riêng. Giá đã chốt200Diamond/vé, một vé/lượt, x10 dùng10vé. Mua xong chưa quay thì vé vẫn trong kho. UX tự mua vé thiếu rồi quay, nguồn nhận/cấp đầu/giới hạn mua còn cần cụ thể hóa; không tự thêm IAP/shop/quest/drop. Giữ Gold=0, append Diamond, số dư không âm và checked giá×số lượng; codec Unity/.NET cùng round-trip state/receipt/currency.

## Những phần còn cần cụ thể hóa trước triển khai

- Danh sách pool mặc định và trọng số, lượng đá1–3, xác suất cơ sở sau khi bỏ soft pity.
- Thứ tự giải quyết các bảo hiểm/ưu đãi cùng mốc, không cấp trùng phần thưởng.
- Nguồn nhận/cấp Diamond/vé, UX mua/quay, giới hạn mua.
- Múi giờ wishlist và xử lý chỉnh pool đối với slot đã chọn.

## Bằng chứng đọc code

- [HeroData.cs](../Unity/Assets/Zatod/Heroes/HeroData.cs), [HeroDefinitions.cs](../Unity/Assets/Zatod/Heroes/HeroDefinitions.cs), [HeroCatalog.cs](../Unity/Assets/Zatod/Heroes/HeroCatalog.cs): owned/config/factory/validate.
- [InventoryDefinitions.cs](../Unity/Assets/Zatod/Heroes/InventoryDefinitions.cs), [ZatodInventoryActions.cs](../Unity/Assets/Zatod/Combat/ZatodInventoryActions.cs): StarRule, Recruit/Star-Up, receipt và rollback.
- [CraftingDefinitions.cs](../Unity/Assets/Zatod/Heroes/CraftingDefinitions.cs), [ProgressionDefinitions.cs](../Unity/Assets/Zatod/Heroes/ProgressionDefinitions.cs): receipt/currency/checkpoint.
- [PlayerDatabase.cs](../Unity/Assets/Zatod/Heroes/PlayerDatabase.cs), [ZatodSaveMigration.cs](../Unity/Assets/Zatod/Heroes/ZatodSaveMigration.cs), [ZatodProtocol.cs](../Unity/Assets/Zatod/ArenaNetwork/ZatodProtocol.cs), [ZatodServer.cs](../Unity/Assets/Zatod/ArenaNetwork/ZatodServer.cs): persistence/migration/snapshot/dispatch/guards.

Đã đọc/parse JSON và C#: pool11/25/29, InitialStars khớp65 Hero, đủ66 item đá liên kết và bốn Hero ưu đãi đầu. Chỉ cập nhật tài liệu, chưa chạy Unity/test/build hoặc kiểm tài khoản thật.
