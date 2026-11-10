# Làm tiếp PigFarmAI

1. Được chủ repo cấp quyền nếu repo Private; clone source và làm theo README để cấu hình database riêng.
2. Không sử dụng mật khẩu/API key hoặc database của người khác. Không commit `.env`, User Secrets, SQL backup hay log chứa dữ liệu người dùng.
3. Tạo nhánh cho từng công việc:

```bash
git switch main
git pull --ff-only
git switch -c feature/ten-chuc-nang
```

4. Đọc `docs/DAC_TA_HE_THONG.md`, controller/service/model và migrations liên quan trước khi sửa nghiệp vụ. Các mô phỏng trong Placeholder cần được thay bằng luồng backend thực.
5. Giữ số đàn bắt nguồn từ sổ phát sinh, không ghi đè số dư trên lô. Kiểm tra phạm vi phân công ở backend. Phiếu chính thức cần có quy trình điều chỉnh thay vì sửa trực tiếp.
6. Thay đổi schema phải có migration được kiểm tra trên database phát triển; không tự áp dụng lên database dùng chung.
7. Trước khi gửi thay đổi:

```bash
dotnet build PigFarmAI.slnx
dotnet run --project tests/PigFarmAI.Checks/PigFarmAI.Checks.csproj
```

8. Commit, push nhánh và mở Pull Request:

```bash
git add .
git diff --cached
git commit -m "Mo ta thay doi"
git push -u origin feature/ten-chuc-nang
```

PR ghi rõ hành vi trước/sau, cách kiểm tra, thay đổi database nếu có và các giới hạn còn lại. Không đưa thông tin bí mật vào nội dung PR.

## Cấp quyền trên GitHub

Chủ repo vào Settings → Collaborators (hoặc Collaborators and teams) → Add people. Người nhận chấp nhận lời mời rồi clone repo. Repo Private chỉ người được cấp quyền truy cập được.