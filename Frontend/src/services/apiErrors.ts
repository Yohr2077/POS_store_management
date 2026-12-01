import axios from 'axios'

/** A user-facing API error. `message` is always Vietnamese and never technical. */
export interface ApiErrorInfo {
  status: number | null
  message: string
  /** Form field the error belongs to, when the Backend title identifies one. */
  field?: string
  /** Product named by the Backend (checkout 404/409 responses carry a productId extension). */
  productId?: string
}

interface KnownTitle {
  message: string
  field?: string
}

// ProblemDetails titles returned by the catalog controllers, mapped to friendly messages.
const KNOWN_TITLES: Record<string, KnownTitle> = {
  'A product with this SKU already exists.': {
    message: 'SKU đã được dùng cho sản phẩm khác.',
    field: 'sku',
  },
  'A product with this barcode already exists.': {
    message: 'Mã vạch đã được dùng cho sản phẩm khác.',
    field: 'barcode',
  },
  'The SKU or barcode conflicts with another product.': {
    message: 'SKU hoặc mã vạch trùng với một sản phẩm khác.',
  },
  'SKU or barcode is invalid.': {
    message: 'SKU hoặc mã vạch không hợp lệ.',
  },
  'UnitName is required and must be 1 to 50 characters after trimming.': {
    message: 'Đơn vị tính là bắt buộc và tối đa 50 ký tự.',
    field: 'unitName',
  },
  'Product name or description is invalid.': {
    message: 'Tên hoặc mô tả sản phẩm không hợp lệ.',
  },
  'SellingPrice must be a non-negative decimal(18,2) value.': {
    message: 'Giá bán phải là số không âm, tối đa 2 chữ số thập phân.',
    field: 'sellingPrice',
  },
  'CategoryId is invalid.': {
    message: 'Danh mục không hợp lệ.',
    field: 'categoryId',
  },
  'A new product assignment requires an active category.': {
    message: 'Danh mục đã ngừng hoạt động. Vui lòng chọn danh mục đang hoạt động.',
    field: 'categoryId',
  },
  'The product category changed while the update was processed.': {
    message: 'Danh mục của sản phẩm vừa được thay đổi. Vui lòng tải lại và thử lại.',
  },
  'Product cannot be moved to a category that requires expiry dates.': {
    message:
      'Không thể chuyển sang danh mục yêu cầu hạn sử dụng vì sản phẩm còn tồn kho chưa có hạn sử dụng.',
    field: 'categoryId',
  },
  'A category with this name already exists.': {
    message: 'Tên danh mục đã tồn tại.',
    field: 'name',
  },
  'Category name or description is invalid.': {
    message: 'Tên hoặc mô tả danh mục không hợp lệ.',
  },
  'Category cannot require expiry dates while stock is not verifiably assigned to valid lots.':
    {
      message:
        'Không thể bật yêu cầu hạn sử dụng vì danh mục còn tồn kho chưa gắn lô có hạn sử dụng.',
      field: 'requiresExpiryDate',
    },
  'A supplier with this name already exists.': {
    message: 'Tên nhà cung cấp đã tồn tại.',
    field: 'name',
  },
  'Supplier fields are invalid.': {
    message: 'Thông tin nhà cung cấp không hợp lệ.',
  },
  // PurchasesController
  'Purchase order not found.': {
    message: 'Không tìm thấy phiếu mua hàng.',
  },
  'Purchase request is invalid.': {
    message:
      'Phiếu mua hàng không hợp lệ. Kiểm tra nhà cung cấp, số lượng, đơn giá và sản phẩm không được trùng.',
  },
  'The supplier is inactive.': {
    message: 'Nhà cung cấp đã ngừng hợp tác.',
    field: 'supplierId',
  },
  'One or more products are inactive.': {
    message: 'Có sản phẩm đã ngừng kinh doanh. Vui lòng bỏ sản phẩm đó khỏi phiếu.',
  },
  'The purchase order conflicts with an existing operation.': {
    message: 'Phiếu mua hàng đã có phiếu nhận hàng đang xử lý hoặc vừa được thay đổi. Vui lòng tải lại.',
  },
  'The purchase order is not in an editable state.': {
    message: 'Phiếu mua hàng không còn ở trạng thái nháp nên không thể thay đổi.',
  },
  // ReceivingsController
  'Purchase or receiving record not found.': {
    message: 'Không tìm thấy phiếu mua hàng hoặc phiếu nhận hàng.',
  },
  'Receiving request is invalid.': {
    message:
      'Dữ liệu nhận hàng không hợp lệ: số lượng không được vượt số đặt, mã lô không được trùng, hạn sử dụng phải có khi danh mục yêu cầu và không được ở quá khứ.',
  },
  'The receiving operation conflicts with an existing record.': {
    message: 'Phiếu nhận hàng bị xung đột với thao tác khác. Vui lòng tải lại và thử lại.',
  },
  'The receiving record is not in a draft state.': {
    message: 'Phiếu nhận hàng không còn ở trạng thái nháp.',
  },
  'A zero-receipt receiving cannot be confirmed.': {
    message: 'Không thể xác nhận phiếu nhận hàng có tổng số lượng bằng 0. Hãy hủy phiếu mua hàng thay vì xác nhận.',
  },
  'Zero-receipt cancellation requires all received quantities to be zero.': {
    message: 'Chỉ hủy được khi tổng số lượng thực nhận bằng 0.',
  },
  'The lot already exists with a different ExpiryDate.': {
    message: 'Mã lô đã tồn tại với hạn sử dụng khác. Hãy dùng đúng hạn sử dụng của lô hoặc mã lô khác.',
  },
  'The category expiry policy changed after the draft was created.': {
    message: 'Danh mục vừa chuyển sang yêu cầu hạn sử dụng. Hãy cập nhật hạn sử dụng cho các lô rồi thử lại.',
  },
  'A lot in this receiving has expired since the draft was created.': {
    message: 'Có lô đã hết hạn sau khi lưu nháp. Hãy sửa hạn sử dụng hoặc bỏ lô đó.',
  },
  'Every positive received quantity must be assigned to a valid lot.': {
    message: 'Mỗi số lượng thực nhận phải gắn với một lô hợp lệ.',
  },
  // SalesController (checkout and sales lookup)
  'Checkout request is invalid.': {
    message: 'Giỏ hàng không hợp lệ. Mỗi sản phẩm chỉ một dòng, số lượng lớn hơn 0 và tối đa 3 chữ số thập phân.',
  },
  'The account is not linked to an active employee.': {
    message: 'Tài khoản chưa được liên kết với nhân viên đang làm việc nên không thể bán hàng.',
  },
  'Product not found.': {
    // Shared by ProductsController and checkout, so the message stays neutral.
    message: 'Không tìm thấy sản phẩm. Sản phẩm có thể không còn tồn tại.',
  },
  'Sales order not found.': {
    message: 'Không tìm thấy đơn hàng hoặc bạn không có quyền xem đơn này.',
  },
  'The product is inactive and cannot be sold.': {
    message: 'Có sản phẩm trong giỏ đã ngừng kinh doanh.',
  },
  'The product has an invalid selling price.': {
    message: 'Có sản phẩm có giá bán không hợp lệ. Vui lòng báo quản lý kiểm tra giá.',
  },
  'The order total must be greater than zero and within the supported range.': {
    message: 'Tổng tiền đơn hàng phải lớn hơn 0.',
  },
  'Insufficient sellable stock.': {
    message: 'Không đủ hàng để bán. Lô hết hạn hoặc thiếu hạn sử dụng không được tính vào tồn bán được.',
  },
  'The checkout conflicts with a concurrent change. Please retry.': {
    message: 'Dữ liệu vừa thay đổi trong lúc thanh toán. Vui lòng kiểm tra lại giỏ hàng và thử lại.',
  },
  // EmployeesController and AccountsController
  'Employee not found.': {
    message: 'Không tìm thấy nhân viên. Dữ liệu có thể đã bị thay đổi.',
    field: 'employeeId',
  },
  'EmployeeId must identify an employee.': {
    message: 'Nhân viên được chọn không hợp lệ. Vui lòng chọn lại.',
    field: 'employeeId',
  },
  'The employee is inactive.': {
    message: 'Hồ sơ nhân viên đang bị khóa nên chưa thể tạo tài khoản. Hãy nhờ Quản lý mở khóa hồ sơ trước.',
    field: 'employeeId',
  },
  'The employee already has an account.': {
    message: 'Nhân viên này đã có tài khoản đăng nhập.',
    field: 'employeeId',
  },
  'Account not found.': {
    message: 'Không tìm thấy tài khoản. Dữ liệu có thể đã bị thay đổi.',
  },
  'Email is invalid.': {
    message: 'Email không hợp lệ.',
    field: 'email',
  },
  'Email is already in use.': {
    message: 'Email đã được dùng cho tài khoản khác.',
    field: 'email',
  },
  'Password does not meet the approved policy.': {
    message: 'Mật khẩu phải dài 15–128 ký tự, chỉ gồm ký tự ASCII in được và không có khoảng trắng.',
    field: 'password',
  },
  'RoleCode must identify an active system role.': {
    message: 'Vai trò không hợp lệ hoặc đã ngừng hoạt động.',
    field: 'roleCode',
  },
  'Employee profile fields are invalid.': {
    message: 'Họ tên là bắt buộc (tối đa 150 ký tự); số điện thoại tối đa 20 ký tự.',
  },
  'The last active ADMIN cannot be disabled or demoted.': {
    message:
      'Không thể khóa hoặc hạ quyền ADMIN cuối cùng đang hoạt động. Hãy tạo hoặc kích hoạt một ADMIN khác trước.',
  },
  'Could not safely serialize the ADMIN account change.': {
    message: 'Đang có thay đổi khác trên tài khoản ADMIN. Vui lòng thử lại sau ít giây.',
  },
  'Use a future self-service password change flow for your own account.': {
    message: 'Không thể tự đặt lại mật khẩu của chính mình tại đây.',
  },
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value)
}

/**
 * Converts any thrown value into a friendly message. Only titles from the known list are
 * translated; every other Backend text (including stack traces) is never shown.
 */
export function toApiError(error: unknown): ApiErrorInfo {
  if (!axios.isAxiosError(error) && !isRecord(error)) {
    return { status: null, message: 'Đã xảy ra lỗi không xác định. Vui lòng thử lại.' }
  }

  const response = isRecord(error) && isRecord(error.response) ? error.response : null
  if (!response || typeof response.status !== 'number') {
    return {
      status: null,
      message: 'Không thể kết nối tới máy chủ. Vui lòng kiểm tra kết nối và thử lại.',
    }
  }

  const status = response.status
  const title = isRecord(response.data) && typeof response.data.title === 'string'
    ? response.data.title
    : null
  const productId = isRecord(response.data) && typeof response.data.productId === 'string'
    ? response.data.productId
    : undefined
  const known = title ? KNOWN_TITLES[title] : undefined
  if (known) {
    return { status, message: known.message, field: known.field, productId }
  }

  switch (status) {
    case 400:
      return { status, message: 'Dữ liệu không hợp lệ. Vui lòng kiểm tra lại thông tin.' }
    case 401:
      return { status, message: 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.' }
    case 403:
      return { status, message: 'Bạn không có quyền thực hiện thao tác này.' }
    case 404:
      return { status, message: 'Không tìm thấy dữ liệu. Dữ liệu có thể đã bị thay đổi.' }
    case 409:
      return { status, message: 'Dữ liệu bị xung đột với thay đổi khác. Vui lòng tải lại và thử lại.' }
    default:
      return status >= 500
        ? { status, message: 'Hệ thống đang gặp sự cố. Vui lòng thử lại sau.' }
        : { status, message: 'Không thể hoàn tất yêu cầu. Vui lòng thử lại.' }
  }
}
