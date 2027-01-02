/** Ask Lapin's FAQ in Vietnamese (see ../faq.ts): an entry's questions, answer, button and keywords; the UI names are the ones of i18n/vi.ts. */
import type { FaqTable } from '../faq';

const VI: FaqTable = {
  units: {
    q: ['Làm sao đổi đơn vị sang mét, xăng-ti-mét hoặc feet?', 'Tôi có thể làm việc bằng feet và inch không?', 'Cài đặt đơn vị nằm ở đâu?'],
    keywords: ['đơn vị', 'don vi', 'mét', 'met', 'xăng-ti-mét', 'xentimet', 'centimet', 'milimet', 'mm', 'cm', 'feet', 'foot', 'inch', 'inches', 'imperial', 'hệ mét', 'chiều dài', 'chieu dai', 'đổi đơn vị'],
    a: 'Quản lý → Tiêu chuẩn vẽ kỹ thuật → Dự án → Đơn vị (hoặc nhấp vào Đơn vị ở cuối cửa sổ): milimét, xăng-ti-mét, mét, feet và inch, hoặc inch. Mọi chiều dài trong các bảng, ô nhập trực tiếp, dòng lệnh và kích thước đều theo đơn vị này; dự án lưu bên trong bằng mét nên đổi đơn vị không bao giờ làm thay đổi mô hình. Một kiểu kích thước cũng có thể có đơn vị riêng.',
    label: 'Mở Tiêu chuẩn vẽ kỹ thuật',
  },
  'copy-move': {
    q: ['Làm sao sao chép một bức tường?', 'Làm sao di chuyển một đối tượng?', 'Tôi kéo tường mà không có gì xảy ra'],
    keywords: ['sao chép', 'sao chep', 'copy', 'nhân bản', 'nhan ban', 'di chuyển', 'di chuyen', 'dời', 'kéo', 'keo', 'dán', 'dan', 'nhân đôi', 'chép'],
    a: 'Chọn đối tượng, rồi chọn Sao chép (hoặc gõ CO rồi nhấn Enter): nhấp một điểm gốc rồi điểm thứ hai; lệnh tiếp tục sao chép cho đến khi nhấn Enter hoặc Esc. Di chuyển (M) hoạt động tương tự. Hoặc kéo: kéo dấu thập ở giữa đối tượng đang chọn để di chuyển nó, giữ Ctrl (⌘ trên Mac) khi kéo để thả ra một bản sao. Nhấn rồi nhả chuột cũng cung cấp cho lệnh hai điểm của nó.',
    label: 'Bắt đầu Sao chép',
  },
  'import-dwg-pdf': {
    q: ['Tôi có thể nhập tệp DWG hoặc PDF không?', 'Làm sao đưa bản vẽ CAD vào?', 'Tôi có thể vẽ đè lên mặt bằng từ AutoCAD không?'],
    keywords: ['nhập', 'nhap', 'import', 'dwg', 'dxf', 'pdf', 'autocad', 'cad', 'bản vẽ', 'ban ve', 'vẽ đè', 'lót nền', 'nền', 'liên kết', 'mặt bằng', 'hình ảnh', 'quét'],
    a: 'DXF thì được: Vẽ kỹ thuật → Nhập DXF đưa các đường của nó vào mặt bằng dưới dạng nét vẽ mà bạn có thể bắt điểm và chỉnh sửa, và đánh dấu "Dưới dạng liên kết" trong hộp thoại của nó sẽ giữ DXF ở dạng liên kết chỉ đọc (Tệp → Liên kết IFC làm điều tương tự với một tệp IFC). DWG cũng được: Tệp → Nhập DXF hoặc DWG… đọc, trong cùng hộp thoại, một tệp DWG do AutoCAD 2004 đến 2018 lưu (và các chương trình ghi các phiên bản đó); các mẫu tô, kích thước, hình elip và spline của nó chưa được đọc từ DWG, vì vậy với những thứ đó, hoặc với DWG cũ hơn hay bản 2007, hãy lưu nó thành DXF từ phần mềm CAD của bạn (Lưu thành → DXF) rồi nhập tệp đó. PDF hoặc hình ảnh: Tệp → Nhập PDF hoặc hình ảnh… (hoặc Vẽ kỹ thuật → PDF hoặc hình ảnh) đưa nó vào để vẽ đè lên; các đường của PDF vector vào dưới dạng nét vẽ theo đúng tỷ lệ nó được vẽ (Vẽ theo tỷ lệ 1:), các hình ảnh của nó và mọi tệp PNG hay JPEG vào dưới dạng hình ảnh trong suốt, còn Vẽ kỹ thuật → Chỉnh tỷ lệ hình ảnh đặt kích thước cho hình ảnh từ hai điểm.',
    label: 'Nhập DXF',
  },
  'roof-gables': {
    q: ['Làm sao tạo đầu hồi cho mái?', 'Làm sao làm mái mansard hoặc mái gãy?', 'Vì sao tường xuyên qua mái?'],
    keywords: ['mái', 'mai', 'đầu hồi', 'dau hoi', 'mansard', 'mái gãy', 'mái dốc', 'độ dốc', 'do doc', 'mái hiên', 'hiên', 'tường', 'tuong', 'xuyên', 'xuyên qua', 'gắn vào mái', 'mái bằng'],
    a: 'Chọn mái: phần của nó trong bảng thuộc tính có hình dạng (bốn mái, hai mái, một mái, mansard, mái bằng), độ dốc, và từng cạnh với loại của nó (mái hiên hoặc đầu hồi), độ dốc và phần nhô ra. Mái mansard có các cạnh đầu hồi là mái gãy. Các tường ở cao độ của mái dừng lại dưới mái và tự nâng lên đến các đầu hồi của nó; tường ở cao độ khác sẽ đi theo mái sau khi dùng Kiến trúc → Gắn vào mái (AR).',
    label: 'Chuyển đến thẻ Kiến trúc',
  },
  levels: {
    q: ['Làm sao thêm một cao độ hoặc đổi chiều cao của nó?', 'Làm sao tạo một tầng mới?', 'Cài đặt cao độ các tầng nằm ở đâu?'],
    keywords: ['cao độ', 'cao do', 'tầng', 'tang', 'chiều cao', 'chieu cao', 'độ cao', 'tầng hầm', 'hầm', 'đỉnh', 'đáy', 'thêm tầng', 'tạo tầng', 'cốt'],
    a: 'Trong trình duyệt dự án, Cao độ → + thêm một cao độ ở phía trên. Chọn một cao độ để xem cao độ đáy và cao độ đỉnh của nó trong bảng thuộc tính, có thể cao hơn hoặc thấp hơn ±0,00; chiều cao của nó là khoảng giữa hai cao độ đó. Dời đáy thì đỉnh vẫn giữ nguyên chỗ cũ.',
  },
  'sheets-pdf': {
    q: ['Làm sao in hoặc xuất ra PDF?', 'Làm sao tạo một bản vẽ?', 'Tôi có thể xuất DXF không?'],
    keywords: ['in ấn', 'xuất', 'xuat', 'pdf', 'dxf', 'bản vẽ', 'ban ve', 'khổ giấy', 'giấy', 'khung tên', 'trình bày', 'bố cục', 'xuất bản vẽ'],
    a: 'Trong trình duyệt dự án, Bản vẽ → + tạo một bản vẽ; kéo các khung nhìn vào đó. Trên thanh của bản vẽ, PDF và DXF sẽ xuất nó ra. Các khung nhìn giữ nguyên tỷ lệ và luôn được liên kết với mô hình.',
  },
  walls: {
    q: ['Làm sao vẽ tường?', 'Làm sao đổi loại tường?'],
    keywords: ['tường', 'tuong', 'vẽ tường', 'loại tường', 'lớp', 'lớp vật liệu', 'độ dày', 'do day', 'bề dày', 'tường ngoài', 'tường trong', 'vách'],
    a: 'Kiến trúc → Tường (hoặc gõ WA): nhấp vào điểm đầu, rồi nhấp vào từng góc; Enter hoặc Esc để kết thúc. Các góc tự nối với nhau. Loại tường (các lớp và độ dày của nó) được chọn trên thanh khi đang vẽ, hoặc đổi cho một bức tường đã chọn trong bảng thuộc tính; Kiến trúc → Loại tường dùng để chỉnh sửa các loại.',
    label: 'Vẽ tường',
  },
  stairs: {
    q: ['Làm sao tạo cầu thang?', 'Làm sao vẽ cầu thang trong nhà?', 'Làm sao đổi hình dạng hoặc số bậc của cầu thang?'],
    keywords: ['cầu thang', 'cau thang', 'thang', 'bậc', 'bac', 'bậc thang', 'mặt bậc', 'cổ bậc', 'chiếu nghỉ', 'chiếu tới', 'vế thang', 'thang xoắn', 'xoắn ốc', 'tay vịn', 'lan can'],
    a: 'Kiến trúc → Cầu thang (ST): nhấp vào chân cầu thang (giữa cổ bậc đầu tiên), rồi nhấp một điểm theo hướng cầu thang đi lên; với cầu thang chữ L hoặc chữ U thì nhấp lần thứ ba, sang trái hoặc phải, để đặt hướng rẽ. Cầu thang đi lên từ tầng của nó đến tầng phía trên, và Lapin tính số cổ bậc và mặt bậc từ chiều cao và quy tắc của loại cầu thang. Hình dạng (thẳng, có chiếu nghỉ, chữ L, chữ U, bậc quạt, xoắn ốc, cong…), chiều rộng, quy tắc và lan can đều đến từ loại: Kiến trúc → Các loại cầu thang, còn Cầu thang theo phác thảo vẽ được mọi đường viền.',
    label: 'Vẽ cầu thang',
  },
  'save-open': {
    q: ['Làm sao lưu dự án của tôi?', 'Tệp của tôi ở đâu?', 'Làm sao mở một dự án?'],
    keywords: ['lưu', 'luu', 'mở', 'tệp', 'tep', 'file', 'dự án', 'du an', 'tải xuống', 'mất', 'khôi phục', 'khoi phuc', 'phục hồi', 'sự cố', 'lapin'],
    a: 'Tệp → Lưu (Ctrl S) ghi ra một tệp .lapin. Trên máy tính để bàn, nó lưu ở nơi bạn đã chọn; trong trình duyệt, Chrome và Edge lưu vào cùng một tệp, còn Safari và Firefox tải nó xuống. Công việc chưa lưu được giữ lại liên tục: sau một sự cố, màn hình bắt đầu sẽ đề nghị khôi phục nó.',
  },
  sections: {
    q: ['Làm sao tạo mặt cắt?', 'Làm sao tạo các mặt đứng?'],
    keywords: ['mặt cắt', 'mat cat', 'cắt', 'đường cắt', 'mặt đứng', 'mat dung', 'lập mặt đứng', 'mặt tiền', 'hình cắt', 'bốn mặt đứng'],
    a: 'Trong trình duyệt dự án, Mặt cắt → + rồi vẽ đường cắt trên mặt bằng (nhấp hai lần, rồi chọn phía nhìn tới); Mặt đứng → + tạo bốn mặt đứng. Mỗi mặt mở ra trong một thẻ và được vẽ từ mô hình, luôn được cập nhật.',
  },
};

export default VI;
