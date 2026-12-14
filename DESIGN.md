---
name: PigFarmAI
description: Hệ thống quản trị vận hành trang trại heo thịt thông minh tích hợp Trợ lý AI
colors:
  primary: "#16a34a"
  primary-dark: "#15803d"
  primary-deep: "#14532d"
  primary-light: "#22c55e"
  primary-subtle: "#dcfce7"
  primary-ghost: "#f0fdf4"
  barn-red: "#9e391e"
  roof-sage: "#87aa73"
  accent-emerald: "#059669"
  info: "#0284c7"
  info-subtle: "#e0f2fe"
  warning: "#d97706"
  warning-subtle: "#fef3c7"
  danger: "#dc2626"
  danger-subtle: "#fee2e2"
  surface: "#ffffff"
  background: "#f8fafc"
  border: "#e2e8f0"
  border-light: "#f1f5f9"
  ink: "#0f172a"
  ink-secondary: "#475569"
  ink-muted: "#64748b"
typography:
  display:
    fontFamily: "'Be Vietnam Pro', -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif"
    fontSize: "1.95rem"
    fontWeight: 700
    lineHeight: 1.2
    letterSpacing: "-0.025em"
  headline:
    fontFamily: "'Be Vietnam Pro', -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif"
    fontSize: "1.35rem"
    fontWeight: 700
    lineHeight: 1.25
    letterSpacing: "-0.015em"
  title:
    fontFamily: "'Be Vietnam Pro', -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif"
    fontSize: "1rem"
    fontWeight: 700
    lineHeight: 1.35
    letterSpacing: "-0.01em"
  body:
    fontFamily: "'Be Vietnam Pro', -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif"
    fontSize: "0.9375rem"
    fontWeight: 400
    lineHeight: 1.5
    letterSpacing: "0em"
  label:
    fontFamily: "'Be Vietnam Pro', -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif"
    fontSize: "0.75rem"
    fontWeight: 600
    lineHeight: 1.3
    letterSpacing: "0.02em"
rounded:
  sm: "8px"
  md: "12px"
  lg: "16px"
  xl: "20px"
  pill: "9999px"
spacing:
  xs: "4px"
  sm: "8px"
  md: "16px"
  lg: "24px"
  xl: "32px"
components:
  button-primary:
    backgroundColor: "{colors.primary}"
    textColor: "{colors.surface}"
    rounded: "{rounded.sm}"
    padding: "8px 16px"
  button-primary-hover:
    backgroundColor: "{colors.primary-dark}"
    textColor: "{colors.surface}"
  button-outline:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.ink}"
    rounded: "{rounded.sm}"
    padding: "8px 16px"
  card-modern:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.ink}"
    rounded: "{rounded.lg}"
    padding: "16px"
  badge-role:
    backgroundColor: "{colors.primary-ghost}"
    textColor: "{colors.primary-dark}"
    rounded: "{rounded.pill}"
    padding: "4px 10px"
---

# PigFarmAI Design System

## Overview

PigFarmAI là ứng dụng vận hành (**Operate mode**) dành cho 4 vai trò trang trại (`CHUTRAI`, `QUANLY`, `NHANVIEN`, `ADMIN`). Hệ thống ưu tiên khả năng quét số liệu nhanh (tồn đàn, cám, hao hụt, ADG/FCR), phân cấp vai trò rõ ràng và thao tác chắc tay trong ca trực hằng ngày trên cả desktop lẫn thiết bị di động.

## Colors

- **Primary (Nông nghiệp & hành động chính):** `#16a34a` (`--farm-primary`), đậm `#15803d` (`--farm-primary-dark`), sâu `#14532d`, nền tint `#f0fdf4` / `#dcfce7`.
- **Semantic Status:**
  - *Info / Quản lý:* `#0284c7` trên nền `#e0f2fe`.
  - *Warning / Chờ duyệt / Gần đầy:* `#d97706` trên nền `#fef3c7`.
  - *Danger / Hao hụt / Quá tải / Tạm khóa:* `#dc2626` trên nền `#fee2e2`.
- **Brand Heritage Accents:** Đỏ mái chuồng `#9e391e` (`--farm-barn-red`) và xanh mái tôn `#87aa73` (`--farm-roof-sage`).
- **Neutrals:** Nền trang `#f8fafc`, bề mặt thẻ `#ffffff`, đường viền `#e2e8f0` / `#f1f5f9`, chữ chính `#0f172a`, phụ `#475569`, mờ `#64748b`.

## Typography

- **Font duy nhất:** `Be Vietnam Pro` (hỗ trợ đầy đủ dấu tiếng Việt sắc nét) fallback sang hệ thống (`-apple-system`, `Segoe UI`, `Roboto`).
- **Số liệu bảng & KPI:** luôn bật `font-variant-numeric: tabular-nums` để cột số con, số kg, ADG, FCR và phần trăm thẳng hàng theo cột dọc.
- **Phân cấp:** tiêu đề trang `1.5rem–1.95rem` (`700–750`), tiêu đề khối `1rem` (`700`), thân văn bản `0.9375rem` (`400`, line-height `1.5`), nhãn bảng/badge `0.72rem–0.78rem` (`600–700`).

## Layout

- **Shell vận hành:** Sidebar cố định bên trái (`--sidebar-width: 270px`, thu gọn trên desktop hoặc ngăn kéo trượt trên `< 992px`), Topbar cố định phía trên (`--header-height: 68px`), vùng nội dung chính `#mainContent` có hỗ trợ chuyển trang **AJAX (PJAX)** giữ nguyên Sidebar, Topbar, kết nối SSE và khung Chatbot nổi.
- **Lưới phản hồi (Responsive Grid):** dùng Bootstrap 5 grid kết hợp CSS Grid cho dải KPI (4 cột desktop → 2 cột tablet → 1–2 cột mobile) và bảng dữ liệu bọc trong `.table-responsive-modern`.

## Elevation & Depth

- Dùng **viền mảnh (`1px solid #e2e8f0`) kết hợp bóng đổ rất nhẹ** (`--farm-shadow-sm`, `--farm-shadow`) thay vì bóng nặng.
- Phân tách lớp độ sâu: nền trang `#f8fafc` → thẻ nội dung `#ffffff` → khối nổi (modal, dropdown, khung chatbot `.ai-chatbot-panel`).
- **Chuyển động:** dùng đường cong giảm tốc mượt tự nhiên `cubic-bezier(0.22, 1, 0.36, 1)` và `cubic-bezier(0.16, 1, 0.3, 1)` (không dùng bounce/elastic); tôn trọng `prefers-reduced-motion: reduce`.

## Shapes

- Bo góc nhất quán theo 4 bậc: `8px` (nút, ô nhập, badge), `12px` (thẻ con, hộp thông báo, segmented filter), `16px–20px` (thẻ lớn, banner vai trò, khung chatbot), `9999px` (pill trạng thái, avatar tròn, nút hành động nổi).
- Không dùng thanh viền dày một cạnh (`border-left: 4px`) trên hộp bo góc; thay bằng viền đều `1px` + nền tint nhẹ + icon dẫn đầu.

## Components

- **Role Hero Banners:** mỗi vai trò trang trại mang một ảnh chụp thực tế riêng biệt (`farm-hero.jpg` cho Chủ trại, `manager-banner.jpg` cho Quản lý, `staff-banner.jpg` cho Nhân viên) phủ lớp scrim chuyển sắc đảm bảo tương phản chữ trắng ≥ 4.5:1.
- **Analytics & Capacity Charts:** thẻ trắng `.chart-surface-card` chứa dải KPI tóm tắt, chú giải tương tác bật/tắt chuỗi Chart.js, đường gióng dọc crosshair và vòng đo sức chứa SVG sắc nét.
- **Chatbot Widget & Full Page:** tiêu đề sáng gọn, thanh chọn phạm vi kiểu segmented control, bong bóng tin nhắn tương phản rõ và ô soạn thảo hợp nhất `.ai-composer-shell`.
- **RBAC & IAM Console (`admin.css`):** bảng tài khoản kèm avatar thật (`AccountAvatarStore`), huy hiệu vai trò `.role-pill-*` có chấm màu định danh và thanh lọc segmented.

## Do's and Don'ts

- **Nên:** giữ số liệu thẳng hàng bằng `tabular-nums`, dùng viền đầy đủ + nền tint nhẹ cho cảnh báo, giữ mọi hành động ghi/duyệt khớp 100% với phân quyền máy chủ.
- **Không nên:** đặt thanh viền dày một phía lên thẻ bo tròn, dùng easing nảy (`bounce`/`elastic`), lạm dụng gradient chói trên màn hình nhập liệu vận hành, hoặc hiển thị nút thao tác dẫn tới lỗi `403 Forbid`.
