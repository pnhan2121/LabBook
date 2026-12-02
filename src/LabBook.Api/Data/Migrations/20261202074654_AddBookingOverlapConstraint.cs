using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LabBook.Api.Data.Migrations
{
    /// <summary>
    /// Chặn trùng lịch (BR-01) ở tầng database để xử lý race condition: BookingService kiểm tra trùng rồi mới INSERT,
    /// nên hai request đến cùng lúc có thể cùng qua bước kiểm tra. Constraint này khiến PostgreSQL từ chối
    /// lượt INSERT thứ hai, bất kể có bao nhiêu request đồng thời.
    ///
    /// Lưu ý khi áp dụng lên database đã có dữ liệu: nếu đang tồn tại hai lượt Pending/Approved chồng giờ
    /// trong cùng phòng thì migration sẽ lỗi; phải hủy/từ chối bớt một lượt trước rồi chạy lại.
    /// </summary>
    public partial class AddBookingOverlapConstraint : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:btree_gist", ",,");

            // Đọc là: không được có hai dòng mà RoomId bằng nhau (=) VÀ khoảng thời gian giao nhau (&&).
            // - tsrange(Start, End) mặc định là nửa mở [Start, End): 09:00-11:00 và 11:00-12:00 không giao nhau,
            //   khớp với điều kiện so sánh chặt của BR-01 trong BookingService (đặt nối tiếp được).
            // - WHERE: chỉ lượt Pending/Approved mới giữ chỗ; Rejected/Cancelled không bị ràng buộc.
            // - Toán tử "=" trên cột int trong index GiST cần extension btree_gist ở trên.
            migrationBuilder.Sql("""
                ALTER TABLE "Bookings"
                ADD CONSTRAINT "EX_Bookings_NoOverlap"
                EXCLUDE USING gist (
                    "RoomId" WITH =,
                    tsrange("StartTime", "EndTime") WITH &&
                )
                WHERE ("Status" IN ('Pending', 'Approved'));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""ALTER TABLE "Bookings" DROP CONSTRAINT "EX_Bookings_NoOverlap";""");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:btree_gist", ",,");
        }
    }
}
