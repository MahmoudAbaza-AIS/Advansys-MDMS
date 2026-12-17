// Measurement data group: ingestion, measurements, exceptions, VEE rules, device events, remote commands.
// English is the source; other locales need native review (decision 21).
const en = {
  statusLabel: {
    HELD: 'Held', VALID: 'Valid', DUPLICATE: 'Duplicate', RECEIVED: 'Received', PROCESSED: 'Processed', NEW: 'New', PICKED: 'Picked', ERROR: 'Error',
    ACCEPTED: 'Accepted', SENT: 'Sent', DELIVERED: 'Delivered', DEAD: 'Dead', INFO: 'Info', PENDING_APPROVAL: 'Waiting for approval', APPROVED: 'Approved',
    DISPATCHED: 'Dispatched', COMPLETED: 'Completed', CANCELLED: 'Cancelled', EXPIRED: 'Expired', ACKNOWLEDGED: 'Acknowledged', DRAFT: 'Draft', CLOSED: 'Closed',
  },
  severity: { ERROR: 'Error', WARNING: 'Warning', INFO: 'Info', CRITICAL: 'Critical' },
  ing: {
    title: 'Ingestion', subtitle: 'Meter data from the head-end system: live feed, manual files and messages, and the initial measurement data (IMD) before VEE.',
    tabs: { live: 'Live feed', upload: 'Upload file', compose: 'Compose message', imd: 'Initial measurement data' },
    today: { title: 'Today', ACCEPTED: 'Accepted', REJECTED: 'Rejected', DUPLICATE: 'Duplicate', HELD: 'Held', inError: 'IMD in error' },
    log: 'Message log', columns: { time: 'Time', interface: 'Interface', message: 'Message', corr: 'Correlation', outcome: 'Outcome', entity: 'Record', error: 'Detail' },
    upload: {
      hint: 'CSV (msg_id, meter_id, date, channel, uom, values separated by ; or reading) or JSON messages. Messages are validated and sent through the HES simulator (demo and test only).',
      file: 'File', paste: 'Or paste the content', process: 'Process', templateCsv: 'CSV template', templateJson: 'JSON template', result: 'Result per message',
      parseError: 'The file could not be read: {error}', noSim: 'Upload needs the HES simulator connection (demo and test environments only).',
    },
    compose: {
      meter: 'Meter', date: 'Date', defect: 'Defect', none: 'None', generate: 'Generate', payload: 'Message (editable JSON)', send: 'Send to MDMS', copy: 'Copy',
      invalidJson: 'The message is not valid JSON.', hint: 'Generates a realistic message for the meter and day from the simulator, optionally with one defect, then sends it through the normal landing path.',
    },
    imd: {
      reprocess: 'Reprocess', reprocessAll: 'Reprocess all in error', reprocessed: '{n} message(s) queued for reprocessing', none: 'No messages in error.',
      columns: { received: 'Received', meter: 'Meter', channel: 'Channel', date: 'Date', status: 'Status', version: 'Version', error: 'Detail', message: 'Message ID' },
    },
    imdDialog: { raw: 'Raw payload', history: 'Processing history', exceptions: 'Exceptions raised', register: 'Register reading', landing: 'Landing message', attempts: 'Attempts' },
    msgDialog: { imds: 'Initial measurement data of this message', correct: 'Correct and resend', noImd: 'No IMD records (the message was rejected before landing).' },
  },
  meas: {
    title: 'Measurements', subtitle: 'Validated, estimated, edited and held channel-days. Open a day to review, correct, estimate, accept or reject it.',
    channel: { primary: 'Main channels', register: 'Registers', all: 'All channels' }, summary: 'Quality summary',
    columns: { date: 'Date', meter: 'Meter', channel: 'Channel', value: 'Total', quality: 'Quality', status: 'Status', version: 'Version' },
  },
  measDlg: {
    prev: 'Previous day', next: 'Next day', chart: 'Intervals with quality markers', values: 'Values', original: 'Original', time: 'Time',
    edit: 'Edit values', save: 'Save correction', cancelEdit: 'Cancel', reason: 'Reason', reasonRequired: 'A reason is required.',
    estimate: 'Estimate invalid / missing', method: 'Estimation method', methods: { INTERP: 'Linear interpolation', HIST: 'Historical average (same interval, recent days)', PROFILE: 'Load profile' },
    accept: 'Accept as is', reject: 'Reject data', rejectReason: 'Reason for rejecting the data', register: 'Register reading', previous: 'Previous reading', advance: 'Advance',
    rollover: 'Dial rollover recognised', history: 'Change history', saved: 'Correction saved (version {v})', estimated: 'Estimated (version {v})', accepted: 'Accepted as final',
    rejected: 'Data rejected', noChanges: 'Change at least one value.', missingDay: 'No data was received for this day.', channels: 'Channels',
  },
  exc: {
    title: 'Exceptions', subtitle: 'VEE findings to review: errors hold the data until resolved; warnings pass and can be waived.',
    filters: { active: 'Active', all: 'All statuses', mine: 'Assigned to me' },
    bulk: { selected: '{n} selected', assignTo: 'Assign to', assign: 'Assign selected', selectPage: 'Select page', clear: 'Clear', assigned: '{n} exception(s) assigned' },
    columns: { id: 'ID', rule: 'Rule', severity: 'Severity', status: 'Status', meter: 'Meter', date: 'Date', age: 'Age', assigned: 'Assigned to', message: 'Message' },
    age: '{n} d',
  },
  excDlg: {
    rule: 'Rule', resolution: 'Resolution', note: 'Note', noteRequired: 'A note is required.', history: 'History', openEditor: 'Open measurement editor',
    resolutions: { ACCEPTED: 'Accept data as is', ESTIMATED: 'Estimate', EDITED: 'Edited in the measurement editor', REJECTED: 'Reject data', REPROCESSED: 'Reprocess IMD', REJECTED_AT_SOURCE: 'Reject at source', NO_ACTION: 'No change needed' },
    assign: 'Assign', start: 'Start work', resolve: 'Resolve', waive: 'Waive warning', comment: 'Add comment', close: 'Close', reopen: 'Reopen',
    heldHint: '“No change needed” is not possible while the data is held.', done: 'Exception {status}', imd: 'IMD', measurement: 'Measurement',
  },
  vee: {
    title: 'VEE rules', subtitle: 'Validation, estimation and editing rules in execution order. Every change creates a new rule-set version with a reason; data keeps the version it was validated with.',
    columns: { seq: '#', rule: 'Rule', applies: 'Applies to', severity: 'Severity', stops: 'Stops chain', params: 'Parameters', enabled: 'Enabled' },
    locked: 'Locked', edit: 'Edit rule', reason: 'Reason for the change', reasonRequired: 'A reason is required.', save: 'Save as new version', saved: 'Rule set version {v} is active',
    togglePrompt: 'Reason for changing {rule}', applies: { A: 'All', E: 'Electricity', W: 'Water', I: 'Intervals', S: 'Registers' }, param: 'Parameter', value: 'Value',
    test: {
      title: 'Test the rule set', meter: 'Meter', date: 'Date', scenario: 'Scenario', run: 'Run test', outcome: 'Outcome', trace: 'Rule trace', findings: 'Findings', notSaved: 'Nothing is saved.',
      scenarios: { landing: 'Received message of that day', normal: 'Normal day', spike: 'Spike', gap: 'Short gap (3 intervals)', longgap: 'Long gap (16 intervals)', negative: 'Negative value', zero: 'Zero day', uom: 'Wrong unit', count: 'Intervals missing at the end' },
    },
    history: 'Rule change history', historyColumns: { version: 'Version', status: 'Status', reason: 'Reason', by: 'By', at: 'At' },
  },
  events: {
    title: 'Device events', subtitle: 'Alarms and events reported by meters (outage, tamper, cover open, leak…). Critical and warning events wait for acknowledgement.',
    columns: { time: 'Occurred', meter: 'Meter', code: 'Event', severity: 'Severity', status: 'Status', details: 'Details', ack: 'Acknowledged by' },
    acknowledge: 'Acknowledge selected', note: 'Note (optional)', acknowledged: '{n} event(s) acknowledged',
  },
  cmd: {
    title: 'Remote commands', subtitle: 'Simulated commands to meters through the head-end. Disconnect and reconnect need a second person to approve (four-eyes).',
    request: 'Request command', type: 'Command', types: { ON_DEMAND_READ: 'On-demand read', DISCONNECT: 'Disconnect', RECONNECT: 'Reconnect', TIME_SYNC: 'Time sync' },
    reason: 'Reason', requested: 'Command {no} requested', waiting: 'Waiting for my approval',
    columns: { no: 'Command', meter: 'Meter', type: 'Command', status: 'Status', requestedBy: 'Requested by', at: 'Requested', approvedBy: 'Approved by', result: 'Result', expires: 'Expires' },
    approve: 'Approve', reject: 'Reject', cancel: 'Cancel', rejectReason: 'Reason for rejecting', fourEyes: 'A second person must approve; you cannot approve your own request.',
  },
};

const ar = {
  statusLabel: {
    HELD: 'معلّق', VALID: 'صالح', DUPLICATE: 'مكرر', RECEIVED: 'مستلم', PROCESSED: 'تمت معالجته', NEW: 'جديد', PICKED: 'قيد الاستلام', ERROR: 'خطأ',
    ACCEPTED: 'مقبول', SENT: 'مُرسل', DELIVERED: 'تم التسليم', DEAD: 'متوقف نهائيًا', INFO: 'معلومة', PENDING_APPROVAL: 'بانتظار الموافقة', APPROVED: 'موافق عليه',
    DISPATCHED: 'أُرسل', COMPLETED: 'مكتمل', CANCELLED: 'ملغى', EXPIRED: 'منتهي الصلاحية', ACKNOWLEDGED: 'تم الإقرار', DRAFT: 'مسودة', CLOSED: 'مغلق',
  },
  severity: { ERROR: 'خطأ', WARNING: 'تحذير', INFO: 'معلومة', CRITICAL: 'حرج' },
  ing: {
    title: 'الاستقبال', subtitle: 'بيانات العدادات من نظام الرأس: التغذية المباشرة والملفات والرسائل اليدوية وبيانات القياس الأولية قبل التحقق.',
    tabs: { live: 'التغذية المباشرة', upload: 'رفع ملف', compose: 'إنشاء رسالة', imd: 'بيانات القياس الأولية' },
    today: { title: 'اليوم', ACCEPTED: 'مقبولة', REJECTED: 'مرفوضة', DUPLICATE: 'مكررة', HELD: 'معلّقة', inError: 'بيانات أولية خاطئة' },
    log: 'سجل الرسائل', columns: { time: 'الوقت', interface: 'الواجهة', message: 'الرسالة', corr: 'معرف الارتباط', outcome: 'النتيجة', entity: 'السجل', error: 'التفاصيل' },
    upload: {
      hint: 'ملف CSV ‏(msg_id وmeter_id وdate وchannel وuom وقيم مفصولة بـ ; أو reading) أو رسائل JSON. تُتحقق الرسائل وتُرسل عبر محاكي HES (للعرض والاختبار فقط).',
      file: 'الملف', paste: 'أو الصق المحتوى', process: 'معالجة', templateCsv: 'قالب CSV', templateJson: 'قالب JSON', result: 'النتيجة لكل رسالة',
      parseError: 'تعذّرت قراءة الملف: {error}', noSim: 'يتطلب الرفع الاتصال بمحاكي HES (بيئات العرض والاختبار فقط).',
    },
    compose: {
      meter: 'العداد', date: 'التاريخ', defect: 'العيب', none: 'بدون', generate: 'إنشاء', payload: 'الرسالة (JSON قابل للتعديل)', send: 'إرسال إلى MDMS', copy: 'نسخ',
      invalidJson: 'الرسالة ليست JSON صالحًا.', hint: 'ينشئ رسالة واقعية للعداد واليوم من المحاكي مع عيب واحد اختياري، ثم يرسلها عبر مسار الاستقبال المعتاد.',
    },
    imd: {
      reprocess: 'إعادة المعالجة', reprocessAll: 'إعادة معالجة كل الخاطئة', reprocessed: 'تمت جدولة {n} رسالة لإعادة المعالجة', none: 'لا توجد رسائل خاطئة.',
      columns: { received: 'الاستلام', meter: 'العداد', channel: 'القناة', date: 'التاريخ', status: 'الحالة', version: 'الإصدار', error: 'التفاصيل', message: 'معرف الرسالة' },
    },
    imdDialog: { raw: 'البيانات الخام', history: 'سجل المعالجة', exceptions: 'الاستثناءات الناتجة', register: 'قراءة المسجّل', landing: 'رسالة الاستقبال', attempts: 'المحاولات' },
    msgDialog: { imds: 'بيانات القياس الأولية لهذه الرسالة', correct: 'تصحيح وإعادة الإرسال', noImd: 'لا توجد سجلات (رُفضت الرسالة قبل استقبالها).' },
  },
  meas: {
    title: 'القياسات', subtitle: 'أيام القنوات المتحقق منها والمقدّرة والمعدّلة والمعلّقة. افتح يومًا لمراجعته أو تصحيحه أو تقديره أو قبوله أو رفضه.',
    channel: { primary: 'القنوات الرئيسية', register: 'المسجّلات', all: 'كل القنوات' }, summary: 'ملخص الجودة',
    columns: { date: 'التاريخ', meter: 'العداد', channel: 'القناة', value: 'الإجمالي', quality: 'الجودة', status: 'الحالة', version: 'الإصدار' },
  },
  measDlg: {
    prev: 'اليوم السابق', next: 'اليوم التالي', chart: 'الفترات مع مؤشرات الجودة', values: 'القيم', original: 'الأصلية', time: 'الوقت',
    edit: 'تعديل القيم', save: 'حفظ التصحيح', cancelEdit: 'إلغاء', reason: 'السبب', reasonRequired: 'السبب مطلوب.',
    estimate: 'تقدير غير الصالح / المفقود', method: 'طريقة التقدير', methods: { INTERP: 'استيفاء خطي', HIST: 'متوسط تاريخي (نفس الفترة، الأيام الأخيرة)', PROFILE: 'منحنى الحمل' },
    accept: 'قبول كما هو', reject: 'رفض البيانات', rejectReason: 'سبب رفض البيانات', register: 'قراءة المسجّل', previous: 'القراءة السابقة', advance: 'الزيادة',
    rollover: 'تم التعرف على دورة كاملة للمؤشر', history: 'سجل التغييرات', saved: 'تم حفظ التصحيح (الإصدار {v})', estimated: 'تم التقدير (الإصدار {v})', accepted: 'قُبلت كنهائية',
    rejected: 'تم رفض البيانات', noChanges: 'غيّر قيمة واحدة على الأقل.', missingDay: 'لم تُستلم بيانات لهذا اليوم.', channels: 'القنوات',
  },
  exc: {
    title: 'الاستثناءات', subtitle: 'نتائج التحقق للمراجعة: الأخطاء تعلّق البيانات حتى تُعالج؛ والتحذيرات تمر ويمكن التنازل عنها.',
    filters: { active: 'النشطة', all: 'كل الحالات', mine: 'المسندة إليّ' },
    bulk: { selected: 'تم تحديد {n}', assignTo: 'إسناد إلى', assign: 'إسناد المحدد', selectPage: 'تحديد الصفحة', clear: 'مسح', assigned: 'تم إسناد {n} استثناء' },
    columns: { id: 'المعرف', rule: 'القاعدة', severity: 'الخطورة', status: 'الحالة', meter: 'العداد', date: 'التاريخ', age: 'العمر', assigned: 'مسند إلى', message: 'الرسالة' },
    age: '{n} يوم',
  },
  excDlg: {
    rule: 'القاعدة', resolution: 'المعالجة', note: 'ملاحظة', noteRequired: 'الملاحظة مطلوبة.', history: 'السجل', openEditor: 'فتح محرر القياس',
    resolutions: { ACCEPTED: 'قبول البيانات كما هي', ESTIMATED: 'تقدير', EDITED: 'تم التعديل في محرر القياس', REJECTED: 'رفض البيانات', REPROCESSED: 'إعادة معالجة البيانات الأولية', REJECTED_AT_SOURCE: 'رفض عند المصدر', NO_ACTION: 'لا حاجة لتغيير' },
    assign: 'إسناد', start: 'بدء العمل', resolve: 'معالجة', waive: 'التنازل عن التحذير', comment: 'إضافة تعليق', close: 'إغلاق', reopen: 'إعادة فتح',
    heldHint: 'لا يمكن اختيار «لا حاجة لتغيير» والبيانات معلّقة.', done: 'الاستثناء {status}', imd: 'البيانات الأولية', measurement: 'القياس',
  },
  vee: {
    title: 'قواعد التحقق والتقدير', subtitle: 'قواعد التحقق والتقدير والتعديل بترتيب التنفيذ. كل تغيير ينشئ إصدارًا جديدًا مع سبب؛ وتحتفظ البيانات بالإصدار الذي تحققت به.',
    columns: { seq: '#', rule: 'القاعدة', applies: 'تنطبق على', severity: 'الخطورة', stops: 'توقف السلسلة', params: 'المعاملات', enabled: 'مفعّلة' },
    locked: 'مقفلة', edit: 'تعديل القاعدة', reason: 'سبب التغيير', reasonRequired: 'السبب مطلوب.', save: 'حفظ كإصدار جديد', saved: 'الإصدار {v} من القواعد نشط',
    togglePrompt: 'سبب تغيير {rule}', applies: { A: 'الكل', E: 'الكهرباء', W: 'المياه', I: 'الفترات', S: 'المسجّلات' }, param: 'المعامل', value: 'القيمة',
    test: {
      title: 'اختبار مجموعة القواعد', meter: 'العداد', date: 'التاريخ', scenario: 'السيناريو', run: 'تشغيل الاختبار', outcome: 'النتيجة', trace: 'تتبع القواعد', findings: 'النتائج', notSaved: 'لا يتم حفظ أي شيء.',
      scenarios: { landing: 'الرسالة المستلمة لذلك اليوم', normal: 'يوم عادي', spike: 'قفزة', gap: 'فجوة قصيرة (3 فترات)', longgap: 'فجوة طويلة (16 فترة)', negative: 'قيمة سالبة', zero: 'يوم صفري', uom: 'وحدة خاطئة', count: 'فترات مفقودة في النهاية' },
    },
    history: 'سجل تغييرات القواعد', historyColumns: { version: 'الإصدار', status: 'الحالة', reason: 'السبب', by: 'بواسطة', at: 'في' },
  },
  events: {
    title: 'أحداث الأجهزة', subtitle: 'الإنذارات والأحداث التي تبلّغ عنها العدادات (انقطاع، عبث، فتح الغطاء، تسرب…). الأحداث الحرجة والتحذيرية تنتظر الإقرار.',
    columns: { time: 'وقت الحدوث', meter: 'العداد', code: 'الحدث', severity: 'الخطورة', status: 'الحالة', details: 'التفاصيل', ack: 'أقرّ به' },
    acknowledge: 'الإقرار بالمحدد', note: 'ملاحظة (اختيارية)', acknowledged: 'تم الإقرار بـ {n} حدث',
  },
  cmd: {
    title: 'الأوامر عن بُعد', subtitle: 'أوامر محاكاة إلى العدادات عبر نظام الرأس. الفصل وإعادة الوصل يحتاجان موافقة شخص ثانٍ (مبدأ العينين الأربع).',
    request: 'طلب أمر', type: 'الأمر', types: { ON_DEMAND_READ: 'قراءة عند الطلب', DISCONNECT: 'فصل', RECONNECT: 'إعادة وصل', TIME_SYNC: 'مزامنة الوقت' },
    reason: 'السبب', requested: 'تم طلب الأمر {no}', waiting: 'بانتظار موافقتي',
    columns: { no: 'الأمر', meter: 'العداد', type: 'الأمر', status: 'الحالة', requestedBy: 'طلبه', at: 'وقت الطلب', approvedBy: 'وافق عليه', result: 'النتيجة', expires: 'ينتهي' },
    approve: 'موافقة', reject: 'رفض', cancel: 'إلغاء', rejectReason: 'سبب الرفض', fourEyes: 'يجب أن يوافق شخص ثانٍ؛ لا يمكنك الموافقة على طلبك.',
  },
};

const fr = {
  statusLabel: {
    HELD: 'En attente', VALID: 'Valide', DUPLICATE: 'Doublon', RECEIVED: 'Reçu', PROCESSED: 'Traité', NEW: 'Nouveau', PICKED: 'Pris en charge', ERROR: 'Erreur',
    ACCEPTED: 'Accepté', SENT: 'Envoyé', DELIVERED: 'Livré', DEAD: 'Abandonné', INFO: 'Info', PENDING_APPROVAL: 'En attente d’approbation', APPROVED: 'Approuvé',
    DISPATCHED: 'Transmis', COMPLETED: 'Terminé', CANCELLED: 'Annulé', EXPIRED: 'Expiré', ACKNOWLEDGED: 'Acquitté', DRAFT: 'Brouillon', CLOSED: 'Clôturé',
  },
  severity: { ERROR: 'Erreur', WARNING: 'Avertissement', INFO: 'Info', CRITICAL: 'Critique' },
  ing: {
    title: 'Réception', subtitle: 'Données de comptage du système de tête : flux en direct, fichiers et messages manuels, et données de mesure initiales (IMD) avant VEE.',
    tabs: { live: 'Flux en direct', upload: 'Importer un fichier', compose: 'Composer un message', imd: 'Données de mesure initiales' },
    today: { title: 'Aujourd’hui', ACCEPTED: 'Acceptés', REJECTED: 'Rejetés', DUPLICATE: 'Doublons', HELD: 'En attente', inError: 'IMD en erreur' },
    log: 'Journal des messages', columns: { time: 'Heure', interface: 'Interface', message: 'Message', corr: 'Corrélation', outcome: 'Résultat', entity: 'Enregistrement', error: 'Détail' },
    upload: {
      hint: 'CSV (msg_id, meter_id, date, channel, uom, valeurs séparées par ; ou reading) ou messages JSON. Les messages sont validés et envoyés via le simulateur HES (démo et test uniquement).',
      file: 'Fichier', paste: 'Ou collez le contenu', process: 'Traiter', templateCsv: 'Modèle CSV', templateJson: 'Modèle JSON', result: 'Résultat par message',
      parseError: 'Le fichier n’a pas pu être lu : {error}', noSim: 'L’import nécessite la connexion au simulateur HES (démo et test uniquement).',
    },
    compose: {
      meter: 'Compteur', date: 'Date', defect: 'Défaut', none: 'Aucun', generate: 'Générer', payload: 'Message (JSON modifiable)', send: 'Envoyer à MDMS', copy: 'Copier',
      invalidJson: 'Le message n’est pas un JSON valide.', hint: 'Génère un message réaliste pour le compteur et le jour depuis le simulateur, avec un défaut facultatif, puis l’envoie par le circuit de réception normal.',
    },
    imd: {
      reprocess: 'Retraiter', reprocessAll: 'Retraiter tout ce qui est en erreur', reprocessed: '{n} message(s) mis en file pour retraitement', none: 'Aucun message en erreur.',
      columns: { received: 'Reçu', meter: 'Compteur', channel: 'Canal', date: 'Date', status: 'Statut', version: 'Version', error: 'Détail', message: 'ID message' },
    },
    imdDialog: { raw: 'Données brutes', history: 'Historique de traitement', exceptions: 'Exceptions levées', register: 'Index relevé', landing: 'Message reçu', attempts: 'Tentatives' },
    msgDialog: { imds: 'Données de mesure initiales de ce message', correct: 'Corriger et renvoyer', noImd: 'Aucune IMD (le message a été rejeté avant réception).' },
  },
  meas: {
    title: 'Mesures', subtitle: 'Jours-canaux validés, estimés, modifiés et en attente. Ouvrez un jour pour le vérifier, le corriger, l’estimer, l’accepter ou le rejeter.',
    channel: { primary: 'Canaux principaux', register: 'Index', all: 'Tous les canaux' }, summary: 'Synthèse qualité',
    columns: { date: 'Date', meter: 'Compteur', channel: 'Canal', value: 'Total', quality: 'Qualité', status: 'Statut', version: 'Version' },
  },
  measDlg: {
    prev: 'Jour précédent', next: 'Jour suivant', chart: 'Intervalles avec marqueurs de qualité', values: 'Valeurs', original: 'Origine', time: 'Heure',
    edit: 'Modifier les valeurs', save: 'Enregistrer la correction', cancelEdit: 'Annuler', reason: 'Motif', reasonRequired: 'Un motif est obligatoire.',
    estimate: 'Estimer les valeurs invalides / manquantes', method: 'Méthode d’estimation', methods: { INTERP: 'Interpolation linéaire', HIST: 'Moyenne historique (même intervalle, jours récents)', PROFILE: 'Courbe de charge' },
    accept: 'Accepter en l’état', reject: 'Rejeter les données', rejectReason: 'Motif du rejet', register: 'Index relevé', previous: 'Index précédent', advance: 'Avance',
    rollover: 'Passage à zéro reconnu', history: 'Historique des modifications', saved: 'Correction enregistrée (version {v})', estimated: 'Estimé (version {v})', accepted: 'Accepté comme final',
    rejected: 'Données rejetées', noChanges: 'Modifiez au moins une valeur.', missingDay: 'Aucune donnée reçue pour ce jour.', channels: 'Canaux',
  },
  exc: {
    title: 'Exceptions', subtitle: 'Constats VEE à traiter : les erreurs bloquent les données jusqu’à résolution ; les avertissements passent et peuvent être levés.',
    filters: { active: 'Actives', all: 'Tous les statuts', mine: 'Qui me sont attribuées' },
    bulk: { selected: '{n} sélectionnée(s)', assignTo: 'Attribuer à', assign: 'Attribuer la sélection', selectPage: 'Sélectionner la page', clear: 'Effacer', assigned: '{n} exception(s) attribuée(s)' },
    columns: { id: 'ID', rule: 'Règle', severity: 'Gravité', status: 'Statut', meter: 'Compteur', date: 'Date', age: 'Âge', assigned: 'Attribuée à', message: 'Message' },
    age: '{n} j',
  },
  excDlg: {
    rule: 'Règle', resolution: 'Résolution', note: 'Note', noteRequired: 'Une note est obligatoire.', history: 'Historique', openEditor: 'Ouvrir l’éditeur de mesure',
    resolutions: { ACCEPTED: 'Accepter les données en l’état', ESTIMATED: 'Estimer', EDITED: 'Modifié dans l’éditeur de mesure', REJECTED: 'Rejeter les données', REPROCESSED: 'Retraiter l’IMD', REJECTED_AT_SOURCE: 'Rejeter à la source', NO_ACTION: 'Aucune modification nécessaire' },
    assign: 'Attribuer', start: 'Commencer', resolve: 'Résoudre', waive: 'Lever l’avertissement', comment: 'Ajouter un commentaire', close: 'Clôturer', reopen: 'Rouvrir',
    heldHint: '« Aucune modification nécessaire » n’est pas possible tant que les données sont en attente.', done: 'Exception {status}', imd: 'IMD', measurement: 'Mesure',
  },
  vee: {
    title: 'Règles VEE', subtitle: 'Règles de validation, d’estimation et de modification dans l’ordre d’exécution. Chaque modification crée une nouvelle version avec un motif ; les données gardent la version avec laquelle elles ont été validées.',
    columns: { seq: '#', rule: 'Règle', applies: 'S’applique à', severity: 'Gravité', stops: 'Arrête la chaîne', params: 'Paramètres', enabled: 'Active' },
    locked: 'Verrouillée', edit: 'Modifier la règle', reason: 'Motif de la modification', reasonRequired: 'Un motif est obligatoire.', save: 'Enregistrer comme nouvelle version', saved: 'Version {v} des règles active',
    togglePrompt: 'Motif de la modification de {rule}', applies: { A: 'Tous', E: 'Électricité', W: 'Eau', I: 'Intervalles', S: 'Index' }, param: 'Paramètre', value: 'Valeur',
    test: {
      title: 'Tester le jeu de règles', meter: 'Compteur', date: 'Date', scenario: 'Scénario', run: 'Lancer le test', outcome: 'Résultat', trace: 'Trace des règles', findings: 'Constats', notSaved: 'Rien n’est enregistré.',
      scenarios: { landing: 'Message reçu ce jour-là', normal: 'Jour normal', spike: 'Pic', gap: 'Trou court (3 intervalles)', longgap: 'Trou long (16 intervalles)', negative: 'Valeur négative', zero: 'Journée nulle', uom: 'Mauvaise unité', count: 'Intervalles manquants en fin de journée' },
    },
    history: 'Historique des règles', historyColumns: { version: 'Version', status: 'Statut', reason: 'Motif', by: 'Par', at: 'Le' },
  },
  events: {
    title: 'Événements compteurs', subtitle: 'Alarmes et événements remontés par les compteurs (coupure, fraude, ouverture du capot, fuite…). Les événements critiques et d’avertissement attendent un acquittement.',
    columns: { time: 'Survenu', meter: 'Compteur', code: 'Événement', severity: 'Gravité', status: 'Statut', details: 'Détails', ack: 'Acquitté par' },
    acknowledge: 'Acquitter la sélection', note: 'Note (facultative)', acknowledged: '{n} événement(s) acquitté(s)',
  },
  cmd: {
    title: 'Commandes à distance', subtitle: 'Commandes simulées vers les compteurs via le système de tête. Coupure et remise en service exigent l’approbation d’une deuxième personne (quatre yeux).',
    request: 'Demander une commande', type: 'Commande', types: { ON_DEMAND_READ: 'Relève à la demande', DISCONNECT: 'Coupure', RECONNECT: 'Remise en service', TIME_SYNC: 'Synchronisation horaire' },
    reason: 'Motif', requested: 'Commande {no} demandée', waiting: 'En attente de mon approbation',
    columns: { no: 'Commande', meter: 'Compteur', type: 'Commande', status: 'Statut', requestedBy: 'Demandée par', at: 'Demandée le', approvedBy: 'Approuvée par', result: 'Résultat', expires: 'Expire' },
    approve: 'Approuver', reject: 'Rejeter', cancel: 'Annuler', rejectReason: 'Motif du rejet', fourEyes: 'Une deuxième personne doit approuver ; vous ne pouvez pas approuver votre propre demande.',
  },
};

const zh = {
  statusLabel: {
    HELD: '挂起', VALID: '有效', DUPLICATE: '重复', RECEIVED: '已接收', PROCESSED: '已处理', NEW: '新', PICKED: '处理中', ERROR: '错误',
    ACCEPTED: '已接受', SENT: '已发送', DELIVERED: '已交付', DEAD: '已放弃', INFO: '信息', PENDING_APPROVAL: '待审批', APPROVED: '已批准',
    DISPATCHED: '已下发', COMPLETED: '已完成', CANCELLED: '已取消', EXPIRED: '已过期', ACKNOWLEDGED: '已确认', DRAFT: '草稿', CLOSED: '已关闭',
  },
  severity: { ERROR: '错误', WARNING: '警告', INFO: '信息', CRITICAL: '严重' },
  ing: {
    title: '数据接收', subtitle: '来自主站系统的计量数据：实时数据流、手工文件和消息，以及 VEE 之前的初始计量数据（IMD）。',
    tabs: { live: '实时数据流', upload: '上传文件', compose: '编写消息', imd: '初始计量数据' },
    today: { title: '今日', ACCEPTED: '已接受', REJECTED: '已拒绝', DUPLICATE: '重复', HELD: '挂起', inError: '错误的 IMD' },
    log: '消息日志', columns: { time: '时间', interface: '接口', message: '消息', corr: '关联 ID', outcome: '结果', entity: '记录', error: '详情' },
    upload: {
      hint: 'CSV（msg_id、meter_id、date、channel、uom、以 ; 分隔的 values 或 reading）或 JSON 消息。消息经校验后通过 HES 模拟器发送（仅限演示和测试）。',
      file: '文件', paste: '或粘贴内容', process: '处理', templateCsv: 'CSV 模板', templateJson: 'JSON 模板', result: '每条消息的结果',
      parseError: '无法读取文件：{error}', noSim: '上传需要连接 HES 模拟器（仅限演示和测试环境）。',
    },
    compose: {
      meter: '电表', date: '日期', defect: '缺陷', none: '无', generate: '生成', payload: '消息（可编辑 JSON）', send: '发送到 MDMS', copy: '复制',
      invalidJson: '消息不是有效的 JSON。', hint: '由模拟器为该电表和日期生成真实消息，可选一种缺陷，然后通过正常接收路径发送。',
    },
    imd: {
      reprocess: '重新处理', reprocessAll: '重新处理全部错误', reprocessed: '{n} 条消息已排队重新处理', none: '没有错误消息。',
      columns: { received: '接收时间', meter: '电表', channel: '通道', date: '日期', status: '状态', version: '版本', error: '详情', message: '消息 ID' },
    },
    imdDialog: { raw: '原始数据', history: '处理历史', exceptions: '产生的异常', register: '读数', landing: '接收消息', attempts: '尝试次数' },
    msgDialog: { imds: '此消息的初始计量数据', correct: '更正并重新发送', noImd: '没有 IMD 记录（消息在接收前被拒绝）。' },
  },
  meas: {
    title: '计量值', subtitle: '已验证、估算、编辑和挂起的通道日。打开某一天进行审核、更正、估算、接受或拒绝。',
    channel: { primary: '主通道', register: '读数通道', all: '全部通道' }, summary: '质量汇总',
    columns: { date: '日期', meter: '电表', channel: '通道', value: '合计', quality: '质量', status: '状态', version: '版本' },
  },
  measDlg: {
    prev: '前一天', next: '后一天', chart: '带质量标记的时段', values: '数值', original: '原值', time: '时间',
    edit: '编辑数值', save: '保存更正', cancelEdit: '取消', reason: '原因', reasonRequired: '必须填写原因。',
    estimate: '估算无效/缺失值', method: '估算方法', methods: { INTERP: '线性插值', HIST: '历史平均（同时段，近几天）', PROFILE: '负荷曲线' },
    accept: '按原样接受', reject: '拒绝数据', rejectReason: '拒绝数据的原因', register: '读数', previous: '上次读数', advance: '增量',
    rollover: '已识别表盘翻转', history: '变更历史', saved: '更正已保存（版本 {v}）', estimated: '已估算（版本 {v}）', accepted: '已接受为定稿',
    rejected: '数据已拒绝', noChanges: '请至少修改一个值。', missingDay: '当天未收到数据。', channels: '通道',
  },
  exc: {
    title: '异常', subtitle: '待审核的 VEE 结果：错误会挂起数据直至解决；警告会放行并可豁免。',
    filters: { active: '活动', all: '全部状态', mine: '分配给我' },
    bulk: { selected: '已选 {n} 项', assignTo: '分配给', assign: '分配所选', selectPage: '选择本页', clear: '清除', assigned: '已分配 {n} 个异常' },
    columns: { id: 'ID', rule: '规则', severity: '严重性', status: '状态', meter: '电表', date: '日期', age: '时长', assigned: '分配给', message: '消息' },
    age: '{n} 天',
  },
  excDlg: {
    rule: '规则', resolution: '处理方式', note: '备注', noteRequired: '必须填写备注。', history: '历史', openEditor: '打开计量编辑器',
    resolutions: { ACCEPTED: '按原样接受数据', ESTIMATED: '估算', EDITED: '已在计量编辑器中编辑', REJECTED: '拒绝数据', REPROCESSED: '重新处理 IMD', REJECTED_AT_SOURCE: '在源头拒绝', NO_ACTION: '无需更改' },
    assign: '分配', start: '开始处理', resolve: '解决', waive: '豁免警告', comment: '添加评论', close: '关闭', reopen: '重新打开',
    heldHint: '数据挂起时不能选择“无需更改”。', done: '异常{status}', imd: 'IMD', measurement: '计量值',
  },
  vee: {
    title: 'VEE 规则', subtitle: '按执行顺序排列的验证、估算和编辑规则。每次更改都会创建带原因的新规则集版本；数据保留验证时的版本。',
    columns: { seq: '#', rule: '规则', applies: '适用范围', severity: '严重性', stops: '终止链', params: '参数', enabled: '启用' },
    locked: '锁定', edit: '编辑规则', reason: '更改原因', reasonRequired: '必须填写原因。', save: '另存为新版本', saved: '规则集版本 {v} 已生效',
    togglePrompt: '更改 {rule} 的原因', applies: { A: '全部', E: '电力', W: '水务', I: '时段', S: '读数' }, param: '参数', value: '值',
    test: {
      title: '测试规则集', meter: '电表', date: '日期', scenario: '场景', run: '运行测试', outcome: '结果', trace: '规则追踪', findings: '发现', notSaved: '不会保存任何内容。',
      scenarios: { landing: '当天收到的消息', normal: '正常日', spike: '尖峰', gap: '短缺口（3 个时段）', longgap: '长缺口（16 个时段）', negative: '负值', zero: '零用量日', uom: '单位错误', count: '末尾缺少时段' },
    },
    history: '规则变更历史', historyColumns: { version: '版本', status: '状态', reason: '原因', by: '操作人', at: '时间' },
  },
  events: {
    title: '设备事件', subtitle: '电表上报的告警和事件（停电、窃电、开盖、漏水……）。严重和警告事件等待确认。',
    columns: { time: '发生时间', meter: '电表', code: '事件', severity: '严重性', status: '状态', details: '详情', ack: '确认人' },
    acknowledge: '确认所选', note: '备注（可选）', acknowledged: '已确认 {n} 个事件',
  },
  cmd: {
    title: '远程命令', subtitle: '通过主站向电表发送的模拟命令。断开和恢复连接需要第二人审批（四眼原则）。',
    request: '请求命令', type: '命令', types: { ON_DEMAND_READ: '按需抄读', DISCONNECT: '断开', RECONNECT: '恢复连接', TIME_SYNC: '时间同步' },
    reason: '原因', requested: '已请求命令 {no}', waiting: '等待我审批',
    columns: { no: '命令', meter: '电表', type: '命令', status: '状态', requestedBy: '请求人', at: '请求时间', approvedBy: '审批人', result: '结果', expires: '过期' },
    approve: '批准', reject: '拒绝', cancel: '取消', rejectReason: '拒绝原因', fourEyes: '必须由第二人审批；您不能审批自己的请求。',
  },
};

const es = {
  statusLabel: {
    HELD: 'Retenido', VALID: 'Válido', DUPLICATE: 'Duplicado', RECEIVED: 'Recibido', PROCESSED: 'Procesado', NEW: 'Nuevo', PICKED: 'En proceso', ERROR: 'Error',
    ACCEPTED: 'Aceptado', SENT: 'Enviado', DELIVERED: 'Entregado', DEAD: 'Descartado', INFO: 'Info', PENDING_APPROVAL: 'Pendiente de aprobación', APPROVED: 'Aprobado',
    DISPATCHED: 'Despachado', COMPLETED: 'Completado', CANCELLED: 'Cancelado', EXPIRED: 'Vencido', ACKNOWLEDGED: 'Reconocido', DRAFT: 'Borrador', CLOSED: 'Cerrado',
  },
  severity: { ERROR: 'Error', WARNING: 'Advertencia', INFO: 'Info', CRITICAL: 'Crítico' },
  ing: {
    title: 'Recepción', subtitle: 'Datos de medición del sistema de cabecera: flujo en vivo, archivos y mensajes manuales, y los datos de medición iniciales (IMD) antes de VEE.',
    tabs: { live: 'Flujo en vivo', upload: 'Subir archivo', compose: 'Redactar mensaje', imd: 'Datos de medición iniciales' },
    today: { title: 'Hoy', ACCEPTED: 'Aceptados', REJECTED: 'Rechazados', DUPLICATE: 'Duplicados', HELD: 'Retenidos', inError: 'IMD con error' },
    log: 'Registro de mensajes', columns: { time: 'Hora', interface: 'Interfaz', message: 'Mensaje', corr: 'Correlación', outcome: 'Resultado', entity: 'Registro', error: 'Detalle' },
    upload: {
      hint: 'CSV (msg_id, meter_id, date, channel, uom, valores separados por ; o reading) o mensajes JSON. Los mensajes se validan y se envían a través del simulador HES (solo demostración y prueba).',
      file: 'Archivo', paste: 'O pegue el contenido', process: 'Procesar', templateCsv: 'Plantilla CSV', templateJson: 'Plantilla JSON', result: 'Resultado por mensaje',
      parseError: 'No se pudo leer el archivo: {error}', noSim: 'La carga requiere la conexión con el simulador HES (solo entornos de demostración y prueba).',
    },
    compose: {
      meter: 'Medidor', date: 'Fecha', defect: 'Defecto', none: 'Ninguno', generate: 'Generar', payload: 'Mensaje (JSON editable)', send: 'Enviar a MDMS', copy: 'Copiar',
      invalidJson: 'El mensaje no es un JSON válido.', hint: 'Genera un mensaje realista para el medidor y el día desde el simulador, con un defecto opcional, y lo envía por la ruta de recepción normal.',
    },
    imd: {
      reprocess: 'Reprocesar', reprocessAll: 'Reprocesar todos los erróneos', reprocessed: '{n} mensaje(s) en cola para reprocesar', none: 'No hay mensajes con error.',
      columns: { received: 'Recibido', meter: 'Medidor', channel: 'Canal', date: 'Fecha', status: 'Estado', version: 'Versión', error: 'Detalle', message: 'ID de mensaje' },
    },
    imdDialog: { raw: 'Datos en bruto', history: 'Historial de procesamiento', exceptions: 'Excepciones generadas', register: 'Lectura del registro', landing: 'Mensaje recibido', attempts: 'Intentos' },
    msgDialog: { imds: 'Datos de medición iniciales de este mensaje', correct: 'Corregir y reenviar', noImd: 'Sin registros IMD (el mensaje se rechazó antes de recibirse).' },
  },
  meas: {
    title: 'Mediciones', subtitle: 'Días-canal validados, estimados, editados y retenidos. Abra un día para revisarlo, corregirlo, estimarlo, aceptarlo o rechazarlo.',
    channel: { primary: 'Canales principales', register: 'Registros', all: 'Todos los canales' }, summary: 'Resumen de calidad',
    columns: { date: 'Fecha', meter: 'Medidor', channel: 'Canal', value: 'Total', quality: 'Calidad', status: 'Estado', version: 'Versión' },
  },
  measDlg: {
    prev: 'Día anterior', next: 'Día siguiente', chart: 'Intervalos con marcadores de calidad', values: 'Valores', original: 'Original', time: 'Hora',
    edit: 'Editar valores', save: 'Guardar corrección', cancelEdit: 'Cancelar', reason: 'Motivo', reasonRequired: 'El motivo es obligatorio.',
    estimate: 'Estimar inválidos / faltantes', method: 'Método de estimación', methods: { INTERP: 'Interpolación lineal', HIST: 'Promedio histórico (mismo intervalo, días recientes)', PROFILE: 'Perfil de carga' },
    accept: 'Aceptar tal cual', reject: 'Rechazar datos', rejectReason: 'Motivo del rechazo', register: 'Lectura del registro', previous: 'Lectura anterior', advance: 'Avance',
    rollover: 'Vuelta a cero reconocida', history: 'Historial de cambios', saved: 'Corrección guardada (versión {v})', estimated: 'Estimado (versión {v})', accepted: 'Aceptado como final',
    rejected: 'Datos rechazados', noChanges: 'Cambie al menos un valor.', missingDay: 'No se recibieron datos para este día.', channels: 'Canales',
  },
  exc: {
    title: 'Excepciones', subtitle: 'Hallazgos de VEE a revisar: los errores retienen los datos hasta resolverse; las advertencias pasan y pueden dispensarse.',
    filters: { active: 'Activas', all: 'Todos los estados', mine: 'Asignadas a mí' },
    bulk: { selected: '{n} seleccionada(s)', assignTo: 'Asignar a', assign: 'Asignar selección', selectPage: 'Seleccionar página', clear: 'Borrar', assigned: '{n} excepción(es) asignada(s)' },
    columns: { id: 'ID', rule: 'Regla', severity: 'Gravedad', status: 'Estado', meter: 'Medidor', date: 'Fecha', age: 'Antigüedad', assigned: 'Asignada a', message: 'Mensaje' },
    age: '{n} d',
  },
  excDlg: {
    rule: 'Regla', resolution: 'Resolución', note: 'Nota', noteRequired: 'La nota es obligatoria.', history: 'Historial', openEditor: 'Abrir editor de medición',
    resolutions: { ACCEPTED: 'Aceptar los datos tal cual', ESTIMATED: 'Estimar', EDITED: 'Editado en el editor de medición', REJECTED: 'Rechazar datos', REPROCESSED: 'Reprocesar IMD', REJECTED_AT_SOURCE: 'Rechazar en origen', NO_ACTION: 'No se requiere cambio' },
    assign: 'Asignar', start: 'Iniciar trabajo', resolve: 'Resolver', waive: 'Dispensar advertencia', comment: 'Añadir comentario', close: 'Cerrar', reopen: 'Reabrir',
    heldHint: '«No se requiere cambio» no es posible mientras los datos están retenidos.', done: 'Excepción {status}', imd: 'IMD', measurement: 'Medición',
  },
  vee: {
    title: 'Reglas VEE', subtitle: 'Reglas de validación, estimación y edición en orden de ejecución. Cada cambio crea una nueva versión con motivo; los datos conservan la versión con la que se validaron.',
    columns: { seq: '#', rule: 'Regla', applies: 'Se aplica a', severity: 'Gravedad', stops: 'Detiene la cadena', params: 'Parámetros', enabled: 'Activa' },
    locked: 'Bloqueada', edit: 'Editar regla', reason: 'Motivo del cambio', reasonRequired: 'El motivo es obligatorio.', save: 'Guardar como nueva versión', saved: 'La versión {v} de reglas está activa',
    togglePrompt: 'Motivo del cambio de {rule}', applies: { A: 'Todos', E: 'Electricidad', W: 'Agua', I: 'Intervalos', S: 'Registros' }, param: 'Parámetro', value: 'Valor',
    test: {
      title: 'Probar el conjunto de reglas', meter: 'Medidor', date: 'Fecha', scenario: 'Escenario', run: 'Ejecutar prueba', outcome: 'Resultado', trace: 'Traza de reglas', findings: 'Hallazgos', notSaved: 'No se guarda nada.',
      scenarios: { landing: 'Mensaje recibido ese día', normal: 'Día normal', spike: 'Pico', gap: 'Hueco corto (3 intervalos)', longgap: 'Hueco largo (16 intervalos)', negative: 'Valor negativo', zero: 'Día en cero', uom: 'Unidad incorrecta', count: 'Faltan intervalos al final' },
    },
    history: 'Historial de cambios de reglas', historyColumns: { version: 'Versión', status: 'Estado', reason: 'Motivo', by: 'Por', at: 'Fecha' },
  },
  events: {
    title: 'Eventos de dispositivos', subtitle: 'Alarmas y eventos informados por los medidores (corte, manipulación, tapa abierta, fuga…). Los eventos críticos y de advertencia esperan reconocimiento.',
    columns: { time: 'Ocurrido', meter: 'Medidor', code: 'Evento', severity: 'Gravedad', status: 'Estado', details: 'Detalles', ack: 'Reconocido por' },
    acknowledge: 'Reconocer selección', note: 'Nota (opcional)', acknowledged: '{n} evento(s) reconocido(s)',
  },
  cmd: {
    title: 'Comandos remotos', subtitle: 'Comandos simulados a medidores a través de la cabecera. Corte y reconexión requieren la aprobación de una segunda persona (cuatro ojos).',
    request: 'Solicitar comando', type: 'Comando', types: { ON_DEMAND_READ: 'Lectura bajo demanda', DISCONNECT: 'Corte', RECONNECT: 'Reconexión', TIME_SYNC: 'Sincronización horaria' },
    reason: 'Motivo', requested: 'Comando {no} solicitado', waiting: 'Pendientes de mi aprobación',
    columns: { no: 'Comando', meter: 'Medidor', type: 'Comando', status: 'Estado', requestedBy: 'Solicitado por', at: 'Solicitado', approvedBy: 'Aprobado por', result: 'Resultado', expires: 'Vence' },
    approve: 'Aprobar', reject: 'Rechazar', cancel: 'Cancelar', rejectReason: 'Motivo del rechazo', fourEyes: 'Una segunda persona debe aprobar; no puede aprobar su propia solicitud.',
  },
};

const ur = {
  statusLabel: {
    HELD: 'روکا گیا', VALID: 'درست', DUPLICATE: 'دہرا', RECEIVED: 'موصول', PROCESSED: 'پروسیس شدہ', NEW: 'نیا', PICKED: 'زیر عمل', ERROR: 'غلطی',
    ACCEPTED: 'قبول', SENT: 'بھیجا گیا', DELIVERED: 'پہنچا دیا گیا', DEAD: 'ترک شدہ', INFO: 'معلومات', PENDING_APPROVAL: 'منظوری کا منتظر', APPROVED: 'منظور',
    DISPATCHED: 'روانہ', COMPLETED: 'مکمل', CANCELLED: 'منسوخ', EXPIRED: 'میعاد ختم', ACKNOWLEDGED: 'تسلیم شدہ', DRAFT: 'مسودہ', CLOSED: 'بند',
  },
  severity: { ERROR: 'غلطی', WARNING: 'انتباہ', INFO: 'معلومات', CRITICAL: 'سنگین' },
  ing: {
    title: 'وصولی', subtitle: 'ہیڈ اینڈ سسٹم سے میٹر ڈیٹا: براہ راست فیڈ، دستی فائلیں اور پیغامات، اور VEE سے پہلے کا ابتدائی پیمائشی ڈیٹا (IMD)۔',
    tabs: { live: 'براہ راست فیڈ', upload: 'فائل اپ لوڈ', compose: 'پیغام لکھیں', imd: 'ابتدائی پیمائشی ڈیٹا' },
    today: { title: 'آج', ACCEPTED: 'قبول', REJECTED: 'مسترد', DUPLICATE: 'دہرے', HELD: 'روکے گئے', inError: 'غلط IMD' },
    log: 'پیغامات کا لاگ', columns: { time: 'وقت', interface: 'انٹرفیس', message: 'پیغام', corr: 'کوریلیشن', outcome: 'نتیجہ', entity: 'ریکارڈ', error: 'تفصیل' },
    upload: {
      hint: 'CSV ‏(msg_id، meter_id، date، channel، uom، ; سے الگ قدریں یا reading) یا JSON پیغامات۔ پیغامات کی جانچ کے بعد HES سمیولیٹر کے ذریعے بھیجے جاتے ہیں (صرف ڈیمو اور ٹیسٹ)۔',
      file: 'فائل', paste: 'یا مواد چسپاں کریں', process: 'پروسیس کریں', templateCsv: 'CSV سانچہ', templateJson: 'JSON سانچہ', result: 'ہر پیغام کا نتیجہ',
      parseError: 'فائل نہیں پڑھی جا سکی: {error}', noSim: 'اپ لوڈ کے لیے HES سمیولیٹر سے رابطہ درکار ہے (صرف ڈیمو اور ٹیسٹ ماحول)۔',
    },
    compose: {
      meter: 'میٹر', date: 'تاریخ', defect: 'نقص', none: 'کوئی نہیں', generate: 'بنائیں', payload: 'پیغام (قابل ترمیم JSON)', send: 'MDMS کو بھیجیں', copy: 'کاپی کریں',
      invalidJson: 'پیغام درست JSON نہیں ہے۔', hint: 'سمیولیٹر سے میٹر اور دن کے لیے حقیقت جیسا پیغام بناتا ہے، اختیاری طور پر ایک نقص کے ساتھ، پھر عام وصولی کے راستے سے بھیجتا ہے۔',
    },
    imd: {
      reprocess: 'دوبارہ پروسیس', reprocessAll: 'تمام غلط دوبارہ پروسیس کریں', reprocessed: '{n} پیغامات دوبارہ پروسیسنگ کی قطار میں', none: 'کوئی غلط پیغام نہیں۔',
      columns: { received: 'موصولی', meter: 'میٹر', channel: 'چینل', date: 'تاریخ', status: 'حالت', version: 'ورژن', error: 'تفصیل', message: 'پیغام آئی ڈی' },
    },
    imdDialog: { raw: 'خام ڈیٹا', history: 'پروسیسنگ کی تاریخ', exceptions: 'پیدا ہونے والے استثنا', register: 'رجسٹر ریڈنگ', landing: 'وصول شدہ پیغام', attempts: 'کوششیں' },
    msgDialog: { imds: 'اس پیغام کا ابتدائی پیمائشی ڈیٹا', correct: 'درست کر کے دوبارہ بھیجیں', noImd: 'کوئی IMD ریکارڈ نہیں (پیغام وصولی سے پہلے مسترد ہوا)۔' },
  },
  meas: {
    title: 'پیمائشیں', subtitle: 'تصدیق شدہ، تخمینی، ترمیم شدہ اور روکے گئے چینل دن۔ جائزہ، درستی، تخمینہ، قبول یا مسترد کرنے کے لیے دن کھولیں۔',
    channel: { primary: 'بنیادی چینل', register: 'رجسٹر', all: 'تمام چینل' }, summary: 'معیار کا خلاصہ',
    columns: { date: 'تاریخ', meter: 'میٹر', channel: 'چینل', value: 'کل', quality: 'معیار', status: 'حالت', version: 'ورژن' },
  },
  measDlg: {
    prev: 'پچھلا دن', next: 'اگلا دن', chart: 'معیار کے نشانات کے ساتھ وقفے', values: 'قدریں', original: 'اصل', time: 'وقت',
    edit: 'قدروں میں ترمیم', save: 'درستی محفوظ کریں', cancelEdit: 'منسوخ', reason: 'وجہ', reasonRequired: 'وجہ لازمی ہے۔',
    estimate: 'غلط / غائب کا تخمینہ', method: 'تخمینے کا طریقہ', methods: { INTERP: 'خطی درمیانی قدر', HIST: 'تاریخی اوسط (وہی وقفہ، حالیہ دن)', PROFILE: 'لوڈ پروفائل' },
    accept: 'جیسا ہے قبول کریں', reject: 'ڈیٹا مسترد کریں', rejectReason: 'مسترد کرنے کی وجہ', register: 'رجسٹر ریڈنگ', previous: 'پچھلی ریڈنگ', advance: 'اضافہ',
    rollover: 'ڈائل رول اوور پہچانا گیا', history: 'تبدیلیوں کی تاریخ', saved: 'درستی محفوظ ہو گئی (ورژن {v})', estimated: 'تخمینہ لگایا گیا (ورژن {v})', accepted: 'حتمی کے طور پر قبول',
    rejected: 'ڈیٹا مسترد کر دیا گیا', noChanges: 'کم از کم ایک قدر بدلیں۔', missingDay: 'اس دن کا کوئی ڈیٹا موصول نہیں ہوا۔', channels: 'چینل',
  },
  exc: {
    title: 'استثنا', subtitle: 'جائزے کے لیے VEE نتائج: غلطیاں حل ہونے تک ڈیٹا روکتی ہیں؛ انتباہات گزر جاتے ہیں اور معاف کیے جا سکتے ہیں۔',
    filters: { active: 'فعال', all: 'تمام حالتیں', mine: 'مجھے تفویض' },
    bulk: { selected: '{n} منتخب', assignTo: 'تفویض کریں', assign: 'منتخب کو تفویض کریں', selectPage: 'صفحہ منتخب کریں', clear: 'صاف کریں', assigned: '{n} استثنا تفویض کیے گئے' },
    columns: { id: 'آئی ڈی', rule: 'قاعدہ', severity: 'سنگینی', status: 'حالت', meter: 'میٹر', date: 'تاریخ', age: 'عمر', assigned: 'تفویض', message: 'پیغام' },
    age: '{n} دن',
  },
  excDlg: {
    rule: 'قاعدہ', resolution: 'حل', note: 'نوٹ', noteRequired: 'نوٹ لازمی ہے۔', history: 'تاریخ', openEditor: 'پیمائشی ایڈیٹر کھولیں',
    resolutions: { ACCEPTED: 'ڈیٹا جیسا ہے قبول کریں', ESTIMATED: 'تخمینہ', EDITED: 'پیمائشی ایڈیٹر میں ترمیم ہو چکی', REJECTED: 'ڈیٹا مسترد کریں', REPROCESSED: 'IMD دوبارہ پروسیس کریں', REJECTED_AT_SOURCE: 'ماخذ پر مسترد', NO_ACTION: 'کسی تبدیلی کی ضرورت نہیں' },
    assign: 'تفویض', start: 'کام شروع کریں', resolve: 'حل کریں', waive: 'انتباہ معاف کریں', comment: 'تبصرہ شامل کریں', close: 'بند کریں', reopen: 'دوبارہ کھولیں',
    heldHint: 'ڈیٹا روکا ہوا ہو تو «کسی تبدیلی کی ضرورت نہیں» ممکن نہیں۔', done: 'استثنا {status}', imd: 'IMD', measurement: 'پیمائش',
  },
  vee: {
    title: 'VEE قواعد', subtitle: 'عمل کی ترتیب میں تصدیق، تخمینہ اور ترمیم کے قواعد۔ ہر تبدیلی وجہ کے ساتھ نیا ورژن بناتی ہے؛ ڈیٹا وہی ورژن رکھتا ہے جس سے اس کی تصدیق ہوئی۔',
    columns: { seq: '#', rule: 'قاعدہ', applies: 'لاگو', severity: 'سنگینی', stops: 'سلسلہ روکتا ہے', params: 'پیرامیٹرز', enabled: 'فعال' },
    locked: 'مقفل', edit: 'قاعدہ میں ترمیم', reason: 'تبدیلی کی وجہ', reasonRequired: 'وجہ لازمی ہے۔', save: 'نئے ورژن کے طور پر محفوظ کریں', saved: 'قواعد کا ورژن {v} فعال ہے',
    togglePrompt: '{rule} بدلنے کی وجہ', applies: { A: 'تمام', E: 'بجلی', W: 'پانی', I: 'وقفے', S: 'رجسٹر' }, param: 'پیرامیٹر', value: 'قدر',
    test: {
      title: 'قواعد کی جانچ', meter: 'میٹر', date: 'تاریخ', scenario: 'منظرنامہ', run: 'جانچ چلائیں', outcome: 'نتیجہ', trace: 'قواعد کا سراغ', findings: 'نتائج', notSaved: 'کچھ محفوظ نہیں ہوتا۔',
      scenarios: { landing: 'اس دن موصول شدہ پیغام', normal: 'عام دن', spike: 'اچانک اضافہ', gap: 'مختصر خلا (3 وقفے)', longgap: 'طویل خلا (16 وقفے)', negative: 'منفی قدر', zero: 'صفر دن', uom: 'غلط اکائی', count: 'آخر میں وقفے غائب' },
    },
    history: 'قواعد کی تبدیلیوں کی تاریخ', historyColumns: { version: 'ورژن', status: 'حالت', reason: 'وجہ', by: 'از', at: 'وقت' },
  },
  events: {
    title: 'آلات کے واقعات', subtitle: 'میٹرز کی طرف سے رپورٹ کردہ الارم اور واقعات (بجلی بند، چھیڑ چھاڑ، ڈھکن کھلنا، رساؤ…)۔ سنگین اور انتباہی واقعات تسلیم کیے جانے کے منتظر ہیں۔',
    columns: { time: 'وقوع', meter: 'میٹر', code: 'واقعہ', severity: 'سنگینی', status: 'حالت', details: 'تفصیلات', ack: 'تسلیم کنندہ' },
    acknowledge: 'منتخب تسلیم کریں', note: 'نوٹ (اختیاری)', acknowledged: '{n} واقعات تسلیم کیے گئے',
  },
  cmd: {
    title: 'ریموٹ کمانڈز', subtitle: 'ہیڈ اینڈ کے ذریعے میٹرز کو فرضی کمانڈز۔ منقطع اور دوبارہ جوڑنے کے لیے دوسرے شخص کی منظوری درکار ہے (چار آنکھوں کا اصول)۔',
    request: 'کمانڈ کی درخواست', type: 'کمانڈ', types: { ON_DEMAND_READ: 'فوری ریڈنگ', DISCONNECT: 'منقطع کریں', RECONNECT: 'دوبارہ جوڑیں', TIME_SYNC: 'وقت ہم آہنگی' },
    reason: 'وجہ', requested: 'کمانڈ {no} کی درخواست کی گئی', waiting: 'میری منظوری کے منتظر',
    columns: { no: 'کمانڈ', meter: 'میٹر', type: 'کمانڈ', status: 'حالت', requestedBy: 'درخواست گزار', at: 'درخواست کا وقت', approvedBy: 'منظور کنندہ', result: 'نتیجہ', expires: 'میعاد' },
    approve: 'منظور کریں', reject: 'مسترد کریں', cancel: 'منسوخ کریں', rejectReason: 'مسترد کرنے کی وجہ', fourEyes: 'دوسرے شخص کو منظوری دینی ہوگی؛ آپ اپنی درخواست منظور نہیں کر سکتے۔',
  },
};

export default { en, ar, fr, 'zh-Hans': zh, es, ur };
