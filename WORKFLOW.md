# Quy trình Làm việc Dự án Redliner Unity (4 Bước)

Quy trình chuẩn cho mọi tính năng / giai đoạn phát triển xuyên suốt nhiều phiên chat:

## Chu kỳ 4 Bước
1. **Idea / Đề xuất (User):**
   - User nêu ý tưởng, tính năng mới, hoặc vấn đề cần giải quyết.
2. **Phân tích & Phương án Ngắn gọn (AI):**
   - Tối đa ~1 màn hình, dễ hiểu, gồm:
     - **Mục tiêu**
     - **Phương án đề xuất** (kèm so sánh nhanh nếu có lựa chọn)
     - **Rủi ro / Phụ thuộc**
     - **Phạm vi file/hệ thống sẽ chạm tới**
3. **Duyệt (User):**
   - User xác nhận ("OK / Duyệt") hoặc yêu cầu chỉnh sửa phương án.
4. **Bản Bàn Giao Chi Tiết & Thực Thi (AI):**
   - AI tạo bản bàn giao mới tại `docs/handoffs/NNN_<ten_giai_doan>.md` và cập nhật `HANDOFF_LATEST.md`.
   - Nội dung Bản Bàn Giao gồm:
     - Spec kỹ thuật chi tiết (kiến trúc, class/script, scene, prefab, package).
     - Danh sách file tạo/sửa.
     - Tiêu chí nghiệm thu (Verification Checklist).
     - Ngữ cảnh chuyển tiếp cho phiên chat sau.
   - AI thực thi **đúng theo Bản Bàn Giao** vừa lập, kiểm tra compile/lỗi console, và cập nhật trạng thái vào `HANDOFF_LATEST.md` sau khi hoàn thành.

## Cách bắt đầu một phiên chat mới
Chỉ cần nhắn: *"Đọc `HANDOFF_LATEST.md` và `WORKFLOW.md`, tiếp tục dự án"* — AI sẽ nắm toàn bộ trạng thái hiện tại, các skill/repo đã cài, và lịch sử bàn giao.
