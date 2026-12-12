/**
 * Một dòng chi tiết phiếu mượn chỉ được coi là "đang mượn" khi ở trạng thái Borrowing
 * (hoặc Overdue nếu còn dữ liệu cũ). Các trạng thái đã kết thúc như Returned, Damaged, Lost
 * đều thuộc lịch sử và không còn bị tính là đang mượn hay quá hạn.
 */
export const isLoanDetailActive = (status?: string | null): boolean =>
  status === 'Borrowing' || status === 'Overdue'

