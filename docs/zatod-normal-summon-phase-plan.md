# D41 Triển khai triệu hồi Thường

Lệnh triển khai của người dùng ngày01/12/2026; quyết định hiện hành tại Design D41. Không yêu cầu duyệt lại phạm vi đã chốt.

- [x] Khảo sát nguồn/config/protocol/asset; ảnh chuẩn và manifest trong docs/reference.
- [x] Restore source/config trước thay đổi ở Artifacts/D41Checks/before.zip.
- [x] Model Diamond, véGUID, ConvertStones, state chu kỳ0–10/hard80/wishlist/receipt.
- [x] Core roll1/10, ưu đãi đầu, Hero mới/trùng, mua vé200Diamond, wishlist50/hàng tuần, commit/rollback/retry.
- [x] Config pool65Hero đã có trong nguồn, GameEditor draft/validate/saveall transaction/stale checks.
- [x] Server dispatch và client pending operation, snapshot giới hạn lịch sử, giữ ledger durable.
- [x] Author6bộ FX từ native atlas, ảnh UI/âm thanh nguồn chọn lọc, không bake frame.
- [x] Nối UI vào shortcut, năm tab, nội dung ngoài Thường trống; mua/wishlist/history/rules/results.
- [x] Kiểm core100kdraw và persistence cũ.
- [x] Unity compile/import settings, roundtrip JsonUtility.
- [x] TCPthật: buy/roll/wish/restart/retry/failure/guard; duplicate giữOwned kiểm trong core.
- [x] UIđủ5tab/modal, chuyển tab/đổiaccount/late reply/animation; audio cue/resource có đủ, chưa nghe trên thiết bị.
- [x] Responsive4tỷlệ/safearea và hai lượt review ảnh mới; cleanup/Console.
- [x] Hồi quy combat/Hero/persistence và cập nhật bàn giao cuối; không thử trênOwned thật.

Ngoài phạm vi: gameplay/giao dịch của bốn loại khác, IAP/nạp tiền, tự thêm nguồn nhận hoặc cấp Diamond/vé vào account thật. Dữ liệu mới thiếu Diamond/state nhận0/bộ đếm0; giữ Hero/kho/Campaign. Giá200/vé; không reset Player. Thông số mặc định chưa có backend gốc được ghi riêng trong implementation, chỉnh được ở GameEditor.

Nguồn đầu vào là Crystal Legend tại root, source đã giải nén/manifest đi cùngGit; không yêu cầu APK/ZIP/diagnostic local-only. Artifacts là proof/restore, không là đầu vào duy nhất. Windows chưa đóng gói nếu chưa được yêu cầu theoD37; kiểm compile/Editor/core/TCP thuộc triển khai.
