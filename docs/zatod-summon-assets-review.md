# Kiểm asset và chuẩn bị UI triệu hồi

**Mốc tài liệu:** nội dung dưới là khảo sát trước implement. Sau lệnh thực thi cùng ngày, trạng thái code/art/UI và bằng chứng nghiệm thu nằm tại [bàn giao D41](zatod-normal-summon-implementation.md). Mẫu offline ban đầu chưa áp hệ số UI riêng, không dùng làm ảnh nghiệm thu.

Ngày **01/12/2026, Asia/Saigon**. Người dùng yêu cầu kiểm nguồn Crystal trước implement, dùng ảnh Common Portal làm tham chiếu và chuẩn bị tab cho các loại khác. Gameplay/giao dịch chỉ có ở loại Thường; tab khác vẫn chọn được nhưng nội dung trống theo [Design D41](../Design.md).

## Kết quả kiểm nguồn

- **128 resource ảnh tĩnh** đọc/giải mã được, không thiếu đường dẫn ảnh đầy đủ trong tập khảo sát; **61 resource** thuộc layout `summonScene.lua`.
- Đọc **14 file Lua** gồm scene/controller và layout chính, wishlist, luật, lịch sử, kết quả một/nhiều lượt, thẻ Hero.
- **13 container FCA** qua kiểm ZIP CRC, parse→encode CHA khớp byte, atlas crop/rotation/trim khớp và mọi ID sprite trong timeline được giải quyết.
- Có **11 file audio triệu hồi**; mọi tham chiếu mp3 trong 13 FCA đều có file nguồn. Chưa nghe/kiểm chất lượng phát trên thiết bị.
- Đã xem nền, icon tab Thường, title Common Portal tiếng Anh và render một mẫu Loop của cổng từ dữ liệu native. Nhận diện được cây/cổng/sàn phù hợp ảnh tham chiếu; chưa đối chiếu pixel toàn màn hoặc nghiệm thu renderer Unity.

Manifest [crystal-summon-assets.json](reference/crystal-summon-assets.json) giữ đường dẫn nguồn, kích thước/SHA256 ảnh, vị trí dòng Lua tham chiếu, action/frame/FPS/page/event của FCA và SHA256 audio. Ảnh người dùng [reference.png](reference/d41-summon-ui/reference.png) được chép nguyên byte, **1792×828**; giá trị ví dụ trong screenshot không phải config hoặc số dư được duyệt.

## Ánh xạ asset theo ảnh tham chiếu

Gốc ảnh giải mã: `Crystal Legend/recovered/assets/install_time_pack/remake/`. Asset có chữ ưu tiên overlay `en/`; manifest ghi rõ file thực đã resolve. Gốc FCA mới: `Crystal Legend/recovered/downloads/aab_1.1.100312/patch/pfca/effect/`.

| Phần UI | Nguồn chính | Lưu ý |
| --- | --- | --- |
| Nền phía sau cổng | UI/alpha/1080P/bg/summon_bg.jpg | 2340×1080; cây/cổng/sàn không nằm hết trong ảnh nền này |
| Cây, sàn và cổng phát sáng | eff_UI_SummonCircle_OpenCard.fca | Start/Loop và các action mở theo màu; ghép native sprite nhiều trang |
| Title Common Portal | en/UI/alpha/1080P/summon/title.png | 1349×515 gồm nhiều vùng trong suốt; giữ art gốc, không cắt theo kích thước chữ đơn thuần |
| Nút Recruit x1/x10 | UI/alpha/1080P/common/button_a_butt.png | 231×98; label dữ liệu/text riêng, layout nguồn có capInsets |
| Diamond/vé Thường | UI/alpha/1080P/icon/diamond.png; soulchest_ticket.png | Dùng số dư Player thực; không lấy số từ screenshot |
| Hai ô wishlist và nút đổi | summon/hero_icon_bg.png; summon/transform_btn.png; transform.png/transform_btn2.png | Portrait và sao lấy HeroDefinition/Player, không dùng ảnh Hero trên screenshot làm mặc định |
| Lịch sử | summon/record/summon_record_icon.png | Caption là text; kết quả từ server |
| Hero Info/luật | common/rule_butt.png và layout summonScene | Phải nối đúng ý nghĩa theo nguồn/controller, không suy chỉ từ tên icon |
| Tab Thường | summon/tab_summon_choose.png và tab_summon_unchoose.png | Có trạng thái chọn/chưa chọn |
| Tab định mệnh | summon/tab_destiny_choose.png và tab_destiny_unchoose.png | UI điều hướng, chưa có nội dung/giao dịch |
| Tab giới hạn | summon/tab_timely_choose.png và tab_timely_unchoose.png | Không áp gate hoạt động nguồn để chặn click |
| Tab tân thủ | summon/tab_beginner_choose.png và tab_beginner_unchoose.png | Không mở hệ triệu hồi tân thủ; chỉ tab trống |
| Tab tinh huy | summonrisestar/risestar_icon.png và risestar_icon2.png | Tên resource thực khác quy ước tab_*; không tự suy path riseStar_choose |
| Kết quả/lật thẻ | summonRewardsWindow, summonOneRewardWindow, summonRewardCardWindow và ảnh summon/* | Có tài nguyên cho thẻ Hero/đá, Hero mới, đổi đá và nút quay tiếp |

Các path ảnh từ `summon/` trở đi trong bảng thuộc `UI/alpha/1080P/`. Danh sách đầy đủ/chính xác và các tài nguyên dùng chung có trong manifest, không chỉ bảng rút gọn này.

## Animation và giới hạn importer

| FCA | Page native | Action chính |
| --- | --- | --- |
| SummonCircle_OpenCard | 2048² + 2000² + 827² | Start/Loop:299 frame ở24FPS; Start_green/blue/purple:154; Start_gold:184 |
| SummonCircle_OpenCard_green/blue/purple/gold | Mỗi variant một page | Action mở theo màu tương ứng |
| SummonCircle_Light | Một page | Hiệu ứng cho reward/thẻ |
| SummonDestiny_OpenCard | Hai page | Đã kiểm nguồn cho chuẩn bị sau; chưa import nội dung tab |
| SummonTimely_OpenCard | Hai page | Đã kiểm nguồn cho chuẩn bị sau |
| SummonBeginner_OpenCard | Hai page | Đã kiểm nguồn cho chuẩn bị sau |
| RiseStar_OpenCard | Hai page | Đã kiểm nguồn cho chuẩn bị sau |

Tên trong bảng FCA bỏ prefix `eff_UI_`; manifest còn ghi Destiny_Light và hai variant định mệnh, tổng13 bộ.

Cổng Thường là trường hợp **ba page**, khác448 bộ runtime đang dùng một page native sau migration. Phép bố trí shelf như helper `Import-ZatodAtlases.py` ghép được thành **4052×2880**, dưới4096, pad trong suốt và không resample. Đây là kiểm khả năng ghép về mặt dữ liệu, chưa phải đã xuất/import texture hoặc đo RAM/drawcall trên thiết bị.

Theo D10, khi triển khai dùng atlas ghép mảnh/ma trận/alpha/layer/native timing qua đường Canvas hiện tại, không bake hàng trăm ảnh frame mới. Không phát audio hai lần từ cả event FCA và timer/UI. Giữ trim/pivot, clipping, safe area và tỉ lệ; review chuyển tab/reset animation/pool nếu có.

Runtime hiện chưa có `AnimationSet.txt` cho các resource triệu hồi trong tập này. Helper chuyển đổi atlas hiện chủ yếu đọc AnimationSet và bake-manifest cũ; không chạy helper ghi file để dò. Cần author/import các bộ mới từ nguồn native hoặc mở rộng phần nhập mới có kiểm tra, không dựng manifest giả/đưa Legacy Bake trở lại Assets. 13 bộ đã kiểm nguồn không đồng nghĩa cần đóng gói mọi FX của tab trống trong phase hiện tại.

## Đặc tả UI chuẩn bị cho triển khai

Khung runtime dùng uGUI/TMP như các view hiện có. Ảnh tham chiếu thể hiện Diamond/vé phía trên, title và cổng ở giữa, pity/wishlist ở nửa dưới, hai nút Recruit, tab ở bên phải và nút phụ ở trái. Chuẩn bị cả năm tab; không giới hạn còn ba chỉ vì screenshot đang hiển thị ba loại. Điều chỉnh responsive/safe area theo D22, không kéo giãn toàn màn ảnh1792×828 thành một nút/texture duy nhất.

| Thành phần | Khi chọn Thường | Khi chọn loại chưa triển khai |
| --- | --- | --- |
| Back, điều hướng tab và khung dùng chung | Hiện và thao tác được | Giữ thao tác được |
| Số dư đã có trong phase | Diamond và vé Thường thật | Chỉ khung chung, không sinh số dư/vé riêng giả |
| Selected/unselected của tab | Thường selected | Tab được bấm selected, Thường unselected |
| Title/cổng/pity/wishlist/Recruit/nút phụ của Thường | Hiện theo dữ liệu và trạng thái | Ẩn; không để nội dung Thường sót lại |
| Nội dung chuyên biệt của loại khác | Không có | Trống đúng yêu cầu, không thêm Coming Soon, popup khóa hoặc số liệu mẫu |
| Request gameplay | Chỉ request Thường đã triển khai | Không gọi open/roll/buy/switch-wish của loại khác, không tiêu tài nguyên |
| Quay lại Thường | Phục hồi view theo account/state mới nhất | Không tự quay, reset bảo hiểm, wishlist hoặc tài nguyên |

Đây là ngoại lệ UI có chủ đích đối với gate source Crystal: không dùng Lv70, tổng200 lượt, lịch sự kiện hoặc thời hạn newbie để khóa việc chọn các tab placeholder. Gameplay/backend của các loại đó vẫn ngoài phạm vi. Không bổ sung Currency hoặc item vé cho loại khác chỉ để lấp thanh tài nguyên.

Mỗi tab có panel/context riêng; chuyển tab dọn/hide nội dung và effect UI đang hiển thị. Reply muộn của giao dịch Thường vẫn được áp vào account/receipt đã commit nhưng không được vẽ reward của Thường vào panel trống đang chọn. Rời màn hoặc bỏ animation không hủy thưởng đã commit. Không gắn việc đổi tab vào reset state gacha.

## Checklist bàn giao UI để dùng khi triển khai

- Import chọn lọc art Thường và tab dùng chung từ manifest; giữ locale tiếng Anh phù hợp screenshot và quy tắc tên D16/D17.
- Author atlas/set mới theo D10, xác minh ba page, màu mở, clip/mask/alpha và audio; không coi sample render offline là nghiệm thu Unity.
- Dựng năm tab và state selected/empty, nối riêng gameplay Thường. Không dựng server/pool/save state giả cho loại khác.
- Kiểm chuỗi Thường→mỗi tab trống→Thường, spam/chuyển nhanh, close/reopen, thay account và reply muộn.
- Kiểm bốn tỷ lệ màn hình/safe area theo baseline project; tab/nút không che nhau hoặc mất click trên màn hẹp.
- Sau triển khai mới kiểm Play Mode, snapshot/receipt, Console và thiết bị theo phase-plan. Lượt preflight này không chạy Unity/import/build hoặc click UI runtime.

## Bằng chứng và trạng thái

Script local `Artifacts/CrystalSummonAssets_20261201/audit.py` parse/giải mã mà không thực thi Lua, dùng đúng FCA đã giải nén, không yêu cầu ZIP/APK local-only. Render mẫu `normal-portal-source-sample.png` ở cùng thư mục chỉ là mẫu kiểm nguồn, không phải UI Zatod mới. Manifest/ảnh người dùng đi theo Git để clone khác đọc được.

Đã chuẩn bị ánh xạ asset và đặc tả panel/tab để triển khai. **Chưa tạo/import asset runtime, chưa dựng UI Unity hoặc mở gameplay triệu hồi.** Các số pity12, Diamond1741, vé4/25/1 và Hero wishlist trong screenshot chỉ là trạng thái của ảnh nguồn; không dùng làm giá trị khởi tạo Zatod.
