// Master data group (meters, service points, installations, configurations, accounts, imports) and list controls.
// English is the source; other locales need native review (decision 21).
const en = {
  list: { total: '{n} rows', page: 'Page {page} of {pages}', previous: 'Previous page', next: 'Next page', text: 'Search', all: 'All', loadFailed: 'Could not load the list.' },
  service: { E: 'Electricity', W: 'Water', all: 'All services' },
  common: { edit: 'Edit', new: 'New', yes: 'Yes', no: 'No', optional: 'optional', required: 'Required.' },
  field: {
    meterNo: 'Meter', serialNo: 'Serial number', configCode: 'Configuration', manufacturer: 'Manufacturer', model: 'Model', firmware: 'Firmware',
    status: 'Status', serviceType: 'Service', spNo: 'Service point', accountNo: 'Account', customerName: 'Customer', addressLine: 'Address',
    districtCode: 'District', tariffCode: 'Tariff', premiseClass: 'Premise class', latitude: 'Latitude', longitude: 'Longitude', d1: 'D-1 data',
    source: 'Source', currentMeter: 'Current meter', commissioned: 'Commissioned', phone: 'Phone', email: 'E-mail', customerClass: 'Customer class',
  },
  statusLabel: {
    IN_STOCK: 'In stock', INSTALLED: 'Installed', REMOVED: 'Removed', FAULTY: 'Faulty', RETIRED: 'Retired',
    PENDING_INSTALL: 'Pending installation', ACTIVE: 'Active', INACTIVE: 'Inactive', CLOSED: 'Closed',
    FINAL: 'Final', PENDING: 'Held', MISSING: 'Missing', REJECTED: 'Rejected', OPEN: 'Open', ASSIGNED: 'Assigned', IN_PROGRESS: 'In progress', RESOLVED: 'Resolved', WAIVED: 'Waived',
    DONE: 'Done', PARTIAL: 'Partly imported', FAILED: 'Failed', RUNNING: 'Running',
  },
  premise: { R: 'Residential', C: 'Commercial', I: 'Industrial', G: 'Government' },
  meters: {
    title: 'Meters', subtitle: 'Electricity and water meters, their configuration and installation. Status follows installations.',
    new: 'New meter', edit: 'Edit meter {no}', saved: 'Meter saved', newStatusHint: 'A meter becomes Installed only by recording an installation.',
    configLocked: 'The configuration cannot change after creation (it determines the measuring components).',
  },
  meter360: {
    chart: 'Last 30 days, coloured by worst quality', channels: 'Measuring components', installs: 'Installation history', recent: 'Recent measurements',
    exceptions: 'Exceptions', install: 'Install', remove: 'Remove', exchange: 'Exchange', notFound: 'Meter {no} was not found.', noData: 'No data',
    quality: { V: 'Validated', E: 'Estimated', D: 'Edited', R: 'Rejected', P: 'Pending / held', M: 'No data' },
    columns: { code: 'Component', channel: 'Channel', uom: 'Unit', kind: 'Kind', interval: 'Interval', dialMax: 'Dial maximum', date: 'Date', total: 'Total', version: 'Version', rule: 'Rule', message: 'Message' },
  },
  sp: {
    title: 'Service points', subtitle: 'Supply locations with district, tariff and account. Customer details need the personal-data permission.',
    new: 'New service point', edit: 'Edit service point {no}', saved: 'Service point saved', masked: 'Customer name and address are masked for your role.',
    installedActive: 'A service point with an installed meter must stay Active.',
  },
  sp360: {
    chart: 'Last 40 days across meter exchanges', exchangeMarker: 'Exchange', onDate: 'Meter on a given date', onDateNone: 'No meter installed on that date.',
    onDateResult: '{meter} (installed {from})', usage: 'Usage transactions', calculate: 'Calculate usage', installMeter: 'Install a meter', notFound: 'Service point {no} was not found.',
  },
  inst: {
    title: 'Installations', subtitle: 'Install, remove and exchange events with effective dates. Each day uses the meter installed on that day.',
    record: 'Record event', lookup: 'Which meter was at a service point on a date?', lookupFind: 'Find', lookupResult: '{meter} was installed from {from}{to}.', lookupNone: 'No meter was installed on that date.',
    until: ' until {to}', state: { all: 'All events', current: 'Current', ended: 'Ended', INSTALL: 'Installs', EXCHANGE: 'Exchanges' },
    columns: { event: 'Event', meter: 'Meter', sp: 'Service point', from: 'From', to: 'To', startRead: 'Start read', endRead: 'End read', replaced: 'Replaced meter', reason: 'Reason', by: 'By' },
    event: { INSTALL: 'Install', EXCHANGE: 'Exchange', REMOVE: 'Remove' },
  },
  instForm: {
    title: 'Record installation event', mode: 'Event', date: 'Effective date and time', newMeter: 'New meter', startRead: 'Start read', endRead: 'End read',
    oldEndRead: 'Old meter end read', newStartRead: 'New meter start read', reason: 'Reason', dateFuture: 'The date cannot be after the business date.',
    saved: 'Installation event recorded', reprocessPrompt: '{n} message(s) for {meter} are in error. Reprocess them now?', reprocessed: '{n} message(s) queued for reprocessing',
    reprocessNoPerm: '{n} message(s) for {meter} are in error; ask an integration operator to reprocess them.', notInstalled: 'This meter has no open installation.',
  },
  cfg: {
    title: 'Configurations', subtitle: 'Device configurations define the channels, units and interval length of a meter.',
    meters: '{n} meters', components: '{n} measuring components', kind: { I: 'Interval', S: 'Register' }, minutes: '{n} min',
    note: 'A measuring component is one channel of one meter (meter + channel). Register dial maximums decide when a decrease is a rollover.',
    columns: { channel: 'Channel', type: 'Measurement', uom: 'Unit', kind: 'Kind', interval: 'Interval', dialMax: 'Dial maximum' },
  },
  acc: { title: 'Accounts', subtitle: 'Customer accounts linked to service points.', new: 'New account', edit: 'Edit account {no}', saved: 'Account saved', masked: 'Customer details are masked for your role.' },
  imp: {
    title: 'Imports', subtitle: 'Bulk master data from CSV or Excel. Re-importing the same rows changes nothing; rows with errors are reported.',
    type: 'Import type', types: { ACCOUNT: 'Accounts', SERVICE_POINT: 'Service points', DEVICE: 'Meters', INSTALL: 'Installations' },
    file: 'File (CSV or XLSX)', run: 'Import', template: 'Template', result: 'Result of {job}', errors: 'Rows with errors', none: 'No errors.',
    history: 'Import history', noPermission: 'Running imports needs the import permission.',
    columns: { job: 'Job', type: 'Type', file: 'File', status: 'Status', total: 'Rows', created: 'Created', updated: 'Updated', unchanged: 'Unchanged', failed: 'Failed', by: 'By', at: 'At', row: 'Row', field: 'Field', message: 'Message' },
  },
};

const ar = {
  list: { total: '{n} صف', page: 'الصفحة {page} من {pages}', previous: 'الصفحة السابقة', next: 'الصفحة التالية', text: 'بحث', all: 'الكل', loadFailed: 'تعذّر تحميل القائمة.' },
  service: { E: 'الكهرباء', W: 'المياه', all: 'كل الخدمات' },
  common: { edit: 'تعديل', new: 'جديد', yes: 'نعم', no: 'لا', optional: 'اختياري', required: 'مطلوب.' },
  field: {
    meterNo: 'العداد', serialNo: 'الرقم التسلسلي', configCode: 'التكوين', manufacturer: 'الشركة المصنّعة', model: 'الطراز', firmware: 'البرنامج الثابت',
    status: 'الحالة', serviceType: 'الخدمة', spNo: 'نقطة الخدمة', accountNo: 'الحساب', customerName: 'العميل', addressLine: 'العنوان',
    districtCode: 'المنطقة', tariffCode: 'التعريفة', premiseClass: 'فئة المنشأة', latitude: 'خط العرض', longitude: 'خط الطول', d1: 'بيانات اليوم السابق',
    source: 'المصدر', currentMeter: 'العداد الحالي', commissioned: 'تاريخ التشغيل', phone: 'الهاتف', email: 'البريد الإلكتروني', customerClass: 'فئة العميل',
  },
  statusLabel: {
    IN_STOCK: 'في المخزن', INSTALLED: 'مركّب', REMOVED: 'مفكوك', FAULTY: 'معطّل', RETIRED: 'مُستبعد',
    PENDING_INSTALL: 'بانتظار التركيب', ACTIVE: 'نشط', INACTIVE: 'غير نشط', CLOSED: 'مغلق',
    FINAL: 'نهائي', PENDING: 'معلّق', MISSING: 'مفقود', REJECTED: 'مرفوض', OPEN: 'مفتوح', ASSIGNED: 'مُسند', IN_PROGRESS: 'قيد المعالجة', RESOLVED: 'تمت المعالجة', WAIVED: 'متنازل عنه',
    DONE: 'مكتمل', PARTIAL: 'مستورد جزئيًا', FAILED: 'فشل', RUNNING: 'قيد التشغيل',
  },
  premise: { R: 'سكني', C: 'تجاري', I: 'صناعي', G: 'حكومي' },
  meters: {
    title: 'العدادات', subtitle: 'عدادات الكهرباء والمياه وتكوينها وتركيبها. تتبع الحالة عمليات التركيب.',
    new: 'عداد جديد', edit: 'تعديل العداد {no}', saved: 'تم حفظ العداد', newStatusHint: 'يصبح العداد مركّبًا فقط بتسجيل عملية تركيب.',
    configLocked: 'لا يمكن تغيير التكوين بعد الإنشاء (فهو يحدد مكونات القياس).',
  },
  meter360: {
    chart: 'آخر 30 يومًا، ملوّنة حسب أسوأ جودة', channels: 'مكونات القياس', installs: 'سجل التركيبات', recent: 'القياسات الأخيرة',
    exceptions: 'الاستثناءات', install: 'تركيب', remove: 'فك', exchange: 'استبدال', notFound: 'لم يُعثر على العداد {no}.', noData: 'لا توجد بيانات',
    quality: { V: 'تم التحقق', E: 'مُقدّر', D: 'معدّل', R: 'مرفوض', P: 'معلّق', M: 'لا توجد بيانات' },
    columns: { code: 'المكوّن', channel: 'القناة', uom: 'الوحدة', kind: 'النوع', interval: 'الفترة', dialMax: 'أقصى قراءة للمؤشر', date: 'التاريخ', total: 'الإجمالي', version: 'الإصدار', rule: 'القاعدة', message: 'الرسالة' },
  },
  sp: {
    title: 'نقاط الخدمة', subtitle: 'مواقع التوريد مع المنطقة والتعريفة والحساب. تتطلب بيانات العميل صلاحية البيانات الشخصية.',
    new: 'نقطة خدمة جديدة', edit: 'تعديل نقطة الخدمة {no}', saved: 'تم حفظ نقطة الخدمة', masked: 'اسم العميل وعنوانه محجوبان لدورك.',
    installedActive: 'يجب أن تبقى نقطة الخدمة التي بها عداد مركّب نشطة.',
  },
  sp360: {
    chart: 'آخر 40 يومًا عبر عمليات استبدال العداد', exchangeMarker: 'استبدال', onDate: 'العداد في تاريخ محدد', onDateNone: 'لم يكن هناك عداد مركّب في ذلك التاريخ.',
    onDateResult: '{meter} (مركّب منذ {from})', usage: 'معاملات الاستهلاك', calculate: 'حساب الاستهلاك', installMeter: 'تركيب عداد', notFound: 'لم يُعثر على نقطة الخدمة {no}.',
  },
  inst: {
    title: 'التركيبات', subtitle: 'أحداث التركيب والفك والاستبدال بتواريخ سريانها. يستخدم كل يوم العداد المركّب في ذلك اليوم.',
    record: 'تسجيل حدث', lookup: 'أي عداد كان في نقطة الخدمة في تاريخ معيّن؟', lookupFind: 'بحث', lookupResult: 'كان {meter} مركّبًا من {from}{to}.', lookupNone: 'لم يكن هناك عداد مركّب في ذلك التاريخ.',
    until: ' حتى {to}', state: { all: 'كل الأحداث', current: 'الحالية', ended: 'المنتهية', INSTALL: 'التركيبات', EXCHANGE: 'الاستبدالات' },
    columns: { event: 'الحدث', meter: 'العداد', sp: 'نقطة الخدمة', from: 'من', to: 'إلى', startRead: 'قراءة البداية', endRead: 'قراءة النهاية', replaced: 'العداد المستبدل', reason: 'السبب', by: 'بواسطة' },
    event: { INSTALL: 'تركيب', EXCHANGE: 'استبدال', REMOVE: 'فك' },
  },
  instForm: {
    title: 'تسجيل حدث تركيب', mode: 'الحدث', date: 'تاريخ ووقت السريان', newMeter: 'العداد الجديد', startRead: 'قراءة البداية', endRead: 'قراءة النهاية',
    oldEndRead: 'قراءة نهاية العداد القديم', newStartRead: 'قراءة بداية العداد الجديد', reason: 'السبب', dateFuture: 'لا يمكن أن يكون التاريخ بعد تاريخ العمل.',
    saved: 'تم تسجيل حدث التركيب', reprocessPrompt: 'هناك {n} رسالة خاطئة للعداد {meter}. هل تريد إعادة معالجتها الآن؟', reprocessed: 'تمت جدولة {n} رسالة لإعادة المعالجة',
    reprocessNoPerm: 'هناك {n} رسالة خاطئة للعداد {meter}؛ اطلب من مشغّل التكامل إعادة معالجتها.', notInstalled: 'ليس لهذا العداد تركيب مفتوح.',
  },
  cfg: {
    title: 'التكوينات', subtitle: 'تحدد تكوينات الأجهزة قنوات العداد ووحداته وطول الفترة.',
    meters: '{n} عداد', components: '{n} مكوّن قياس', kind: { I: 'فترات', S: 'مسجّل' }, minutes: '{n} دقيقة',
    note: 'مكوّن القياس هو قناة واحدة لعداد واحد (عداد + قناة). تحدد أقصى قراءة لمؤشر المسجّل متى يكون الانخفاض دورة كاملة.',
    columns: { channel: 'القناة', type: 'القياس', uom: 'الوحدة', kind: 'النوع', interval: 'الفترة', dialMax: 'أقصى قراءة للمؤشر' },
  },
  acc: { title: 'الحسابات', subtitle: 'حسابات العملاء المرتبطة بنقاط الخدمة.', new: 'حساب جديد', edit: 'تعديل الحساب {no}', saved: 'تم حفظ الحساب', masked: 'بيانات العميل محجوبة لدورك.' },
  imp: {
    title: 'الاستيراد', subtitle: 'بيانات أساسية مجمّعة من ملفات CSV أو Excel. إعادة استيراد الصفوف نفسها لا تغيّر شيئًا؛ ويتم الإبلاغ عن الصفوف الخاطئة.',
    type: 'نوع الاستيراد', types: { ACCOUNT: 'الحسابات', SERVICE_POINT: 'نقاط الخدمة', DEVICE: 'العدادات', INSTALL: 'التركيبات' },
    file: 'الملف (CSV أو XLSX)', run: 'استيراد', template: 'قالب', result: 'نتيجة {job}', errors: 'الصفوف الخاطئة', none: 'لا توجد أخطاء.',
    history: 'سجل الاستيراد', noPermission: 'يتطلب تشغيل الاستيراد صلاحية الاستيراد.',
    columns: { job: 'المهمة', type: 'النوع', file: 'الملف', status: 'الحالة', total: 'الصفوف', created: 'أُنشئ', updated: 'حُدّث', unchanged: 'دون تغيير', failed: 'فشل', by: 'بواسطة', at: 'في', row: 'الصف', field: 'الحقل', message: 'الرسالة' },
  },
};

const fr = {
  list: { total: '{n} lignes', page: 'Page {page} sur {pages}', previous: 'Page précédente', next: 'Page suivante', text: 'Rechercher', all: 'Tous', loadFailed: 'Impossible de charger la liste.' },
  service: { E: 'Électricité', W: 'Eau', all: 'Tous les services' },
  common: { edit: 'Modifier', new: 'Nouveau', yes: 'Oui', no: 'Non', optional: 'facultatif', required: 'Obligatoire.' },
  field: {
    meterNo: 'Compteur', serialNo: 'Numéro de série', configCode: 'Configuration', manufacturer: 'Fabricant', model: 'Modèle', firmware: 'Micrologiciel',
    status: 'Statut', serviceType: 'Service', spNo: 'Point de service', accountNo: 'Compte', customerName: 'Client', addressLine: 'Adresse',
    districtCode: 'District', tariffCode: 'Tarif', premiseClass: 'Catégorie de local', latitude: 'Latitude', longitude: 'Longitude', d1: 'Données J-1',
    source: 'Source', currentMeter: 'Compteur actuel', commissioned: 'Mise en service', phone: 'Téléphone', email: 'E-mail', customerClass: 'Catégorie de client',
  },
  statusLabel: {
    IN_STOCK: 'En stock', INSTALLED: 'Installé', REMOVED: 'Déposé', FAULTY: 'Défectueux', RETIRED: 'Réformé',
    PENDING_INSTALL: 'En attente de pose', ACTIVE: 'Actif', INACTIVE: 'Inactif', CLOSED: 'Clôturé',
    FINAL: 'Final', PENDING: 'En attente', MISSING: 'Manquant', REJECTED: 'Rejeté', OPEN: 'Ouvert', ASSIGNED: 'Attribué', IN_PROGRESS: 'En cours', RESOLVED: 'Résolu', WAIVED: 'Levé',
    DONE: 'Terminé', PARTIAL: 'Partiellement importé', FAILED: 'Échec', RUNNING: 'En cours',
  },
  premise: { R: 'Résidentiel', C: 'Commercial', I: 'Industriel', G: 'Administration' },
  meters: {
    title: 'Compteurs', subtitle: 'Compteurs d’électricité et d’eau, leur configuration et leur installation. Le statut suit les installations.',
    new: 'Nouveau compteur', edit: 'Modifier le compteur {no}', saved: 'Compteur enregistré', newStatusHint: 'Un compteur devient Installé uniquement en enregistrant une pose.',
    configLocked: 'La configuration ne peut plus changer après la création (elle détermine les composants de mesure).',
  },
  meter360: {
    chart: '30 derniers jours, couleur selon la pire qualité', channels: 'Composants de mesure', installs: 'Historique des installations', recent: 'Mesures récentes',
    exceptions: 'Exceptions', install: 'Poser', remove: 'Déposer', exchange: 'Remplacer', notFound: 'Compteur {no} introuvable.', noData: 'Aucune donnée',
    quality: { V: 'Validé', E: 'Estimé', D: 'Modifié', R: 'Rejeté', P: 'En attente', M: 'Aucune donnée' },
    columns: { code: 'Composant', channel: 'Canal', uom: 'Unité', kind: 'Type', interval: 'Intervalle', dialMax: 'Maximum du cadran', date: 'Date', total: 'Total', version: 'Version', rule: 'Règle', message: 'Message' },
  },
  sp: {
    title: 'Points de service', subtitle: 'Lieux de fourniture avec district, tarif et compte. Les données client nécessitent la permission données personnelles.',
    new: 'Nouveau point de service', edit: 'Modifier le point de service {no}', saved: 'Point de service enregistré', masked: 'Le nom et l’adresse du client sont masqués pour votre rôle.',
    installedActive: 'Un point de service avec un compteur posé doit rester Actif.',
  },
  sp360: {
    chart: '40 derniers jours à travers les remplacements de compteur', exchangeMarker: 'Remplacement', onDate: 'Compteur à une date donnée', onDateNone: 'Aucun compteur posé à cette date.',
    onDateResult: '{meter} (posé le {from})', usage: 'Transactions de consommation', calculate: 'Calculer la consommation', installMeter: 'Poser un compteur', notFound: 'Point de service {no} introuvable.',
  },
  inst: {
    title: 'Installations', subtitle: 'Poses, déposes et remplacements avec dates d’effet. Chaque jour utilise le compteur posé ce jour-là.',
    record: 'Enregistrer un événement', lookup: 'Quel compteur était sur un point de service à une date ?', lookupFind: 'Chercher', lookupResult: '{meter} était posé depuis le {from}{to}.', lookupNone: 'Aucun compteur posé à cette date.',
    until: ' jusqu’au {to}', state: { all: 'Tous les événements', current: 'En cours', ended: 'Terminés', INSTALL: 'Poses', EXCHANGE: 'Remplacements' },
    columns: { event: 'Événement', meter: 'Compteur', sp: 'Point de service', from: 'Du', to: 'Au', startRead: 'Index de début', endRead: 'Index de fin', replaced: 'Compteur remplacé', reason: 'Motif', by: 'Par' },
    event: { INSTALL: 'Pose', EXCHANGE: 'Remplacement', REMOVE: 'Dépose' },
  },
  instForm: {
    title: 'Enregistrer un événement d’installation', mode: 'Événement', date: 'Date et heure d’effet', newMeter: 'Nouveau compteur', startRead: 'Index de début', endRead: 'Index de fin',
    oldEndRead: 'Index de fin de l’ancien compteur', newStartRead: 'Index de début du nouveau compteur', reason: 'Motif', dateFuture: 'La date ne peut pas être postérieure à la date métier.',
    saved: 'Événement d’installation enregistré', reprocessPrompt: '{n} message(s) du compteur {meter} sont en erreur. Les retraiter maintenant ?', reprocessed: '{n} message(s) mis en file pour retraitement',
    reprocessNoPerm: '{n} message(s) du compteur {meter} sont en erreur ; demandez à un opérateur d’intégration de les retraiter.', notInstalled: 'Ce compteur n’a pas d’installation ouverte.',
  },
  cfg: {
    title: 'Configurations', subtitle: 'Les configurations d’appareil définissent les canaux, les unités et la durée d’intervalle d’un compteur.',
    meters: '{n} compteurs', components: '{n} composants de mesure', kind: { I: 'Intervalles', S: 'Index' }, minutes: '{n} min',
    note: 'Un composant de mesure est un canal d’un compteur (compteur + canal). Le maximum du cadran décide si une baisse d’index est un passage à zéro.',
    columns: { channel: 'Canal', type: 'Mesure', uom: 'Unité', kind: 'Type', interval: 'Intervalle', dialMax: 'Maximum du cadran' },
  },
  acc: { title: 'Comptes', subtitle: 'Comptes clients liés aux points de service.', new: 'Nouveau compte', edit: 'Modifier le compte {no}', saved: 'Compte enregistré', masked: 'Les données client sont masquées pour votre rôle.' },
  imp: {
    title: 'Imports', subtitle: 'Données de référence en masse depuis CSV ou Excel. Réimporter les mêmes lignes ne change rien ; les lignes en erreur sont signalées.',
    type: 'Type d’import', types: { ACCOUNT: 'Comptes', SERVICE_POINT: 'Points de service', DEVICE: 'Compteurs', INSTALL: 'Installations' },
    file: 'Fichier (CSV ou XLSX)', run: 'Importer', template: 'Modèle', result: 'Résultat de {job}', errors: 'Lignes en erreur', none: 'Aucune erreur.',
    history: 'Historique des imports', noPermission: 'Lancer un import nécessite la permission d’import.',
    columns: { job: 'Tâche', type: 'Type', file: 'Fichier', status: 'Statut', total: 'Lignes', created: 'Créées', updated: 'Mises à jour', unchanged: 'Inchangées', failed: 'En échec', by: 'Par', at: 'Le', row: 'Ligne', field: 'Champ', message: 'Message' },
  },
};

const zh = {
  list: { total: '{n} 行', page: '第 {page}/{pages} 页', previous: '上一页', next: '下一页', text: '搜索', all: '全部', loadFailed: '无法加载列表。' },
  service: { E: '电力', W: '水务', all: '全部服务' },
  common: { edit: '编辑', new: '新建', yes: '是', no: '否', optional: '可选', required: '必填。' },
  field: {
    meterNo: '电表', serialNo: '序列号', configCode: '配置', manufacturer: '制造商', model: '型号', firmware: '固件',
    status: '状态', serviceType: '服务', spNo: '服务点', accountNo: '账户', customerName: '客户', addressLine: '地址',
    districtCode: '区域', tariffCode: '费率', premiseClass: '场所类别', latitude: '纬度', longitude: '经度', d1: 'D-1 数据',
    source: '来源', currentMeter: '当前电表', commissioned: '投运时间', phone: '电话', email: '电子邮件', customerClass: '客户类别',
  },
  statusLabel: {
    IN_STOCK: '库存', INSTALLED: '已安装', REMOVED: '已拆除', FAULTY: '故障', RETIRED: '已报废',
    PENDING_INSTALL: '待安装', ACTIVE: '活动', INACTIVE: '停用', CLOSED: '已关闭',
    FINAL: '定稿', PENDING: '挂起', MISSING: '缺失', REJECTED: '已拒绝', OPEN: '未处理', ASSIGNED: '已分配', IN_PROGRESS: '处理中', RESOLVED: '已解决', WAIVED: '已豁免',
    DONE: '完成', PARTIAL: '部分导入', FAILED: '失败', RUNNING: '运行中',
  },
  premise: { R: '居民', C: '商业', I: '工业', G: '政府' },
  meters: {
    title: '电表', subtitle: '电力与水务电表、其配置与安装。状态由安装记录决定。',
    new: '新建电表', edit: '编辑电表 {no}', saved: '电表已保存', newStatusHint: '只有登记安装后电表才会变为已安装。',
    configLocked: '创建后不能更改配置（配置决定计量组件）。',
  },
  meter360: {
    chart: '近 30 天，按最差质量着色', channels: '计量组件', installs: '安装历史', recent: '最近计量值',
    exceptions: '异常', install: '安装', remove: '拆除', exchange: '更换', notFound: '未找到电表 {no}。', noData: '无数据',
    quality: { V: '已验证', E: '估算', D: '已编辑', R: '已拒绝', P: '挂起', M: '无数据' },
    columns: { code: '组件', channel: '通道', uom: '单位', kind: '类型', interval: '时段', dialMax: '表盘最大值', date: '日期', total: '合计', version: '版本', rule: '规则', message: '消息' },
  },
  sp: {
    title: '服务点', subtitle: '包含区域、费率和账户的供应地点。客户信息需要个人数据权限。',
    new: '新建服务点', edit: '编辑服务点 {no}', saved: '服务点已保存', masked: '您的角色无法查看客户姓名和地址。',
    installedActive: '已安装电表的服务点必须保持活动状态。',
  },
  sp360: {
    chart: '近 40 天（含电表更换）', exchangeMarker: '更换', onDate: '指定日期的电表', onDateNone: '该日期未安装电表。',
    onDateResult: '{meter}（{from} 安装）', usage: '用量交易', calculate: '计算用量', installMeter: '安装电表', notFound: '未找到服务点 {no}。',
  },
  inst: {
    title: '安装记录', subtitle: '带生效日期的安装、拆除和更换事件。每天使用当天安装的电表。',
    record: '登记事件', lookup: '某日期某服务点安装的是哪块电表？', lookupFind: '查询', lookupResult: '{meter} 自 {from} 起安装{to}。', lookupNone: '该日期未安装电表。',
    until: '，至 {to}', state: { all: '全部事件', current: '当前', ended: '已结束', INSTALL: '安装', EXCHANGE: '更换' },
    columns: { event: '事件', meter: '电表', sp: '服务点', from: '开始', to: '结束', startRead: '起始读数', endRead: '结束读数', replaced: '被替换电表', reason: '原因', by: '操作人' },
    event: { INSTALL: '安装', EXCHANGE: '更换', REMOVE: '拆除' },
  },
  instForm: {
    title: '登记安装事件', mode: '事件', date: '生效日期和时间', newMeter: '新电表', startRead: '起始读数', endRead: '结束读数',
    oldEndRead: '旧表结束读数', newStartRead: '新表起始读数', reason: '原因', dateFuture: '日期不能晚于业务日期。',
    saved: '安装事件已登记', reprocessPrompt: '电表 {meter} 有 {n} 条错误消息。现在重新处理吗？', reprocessed: '{n} 条消息已排队重新处理',
    reprocessNoPerm: '电表 {meter} 有 {n} 条错误消息；请联系集成操作员重新处理。', notInstalled: '该电表没有未结束的安装记录。',
  },
  cfg: {
    title: '配置', subtitle: '设备配置定义电表的通道、单位和时段长度。',
    meters: '{n} 块电表', components: '{n} 个计量组件', kind: { I: '时段', S: '读数' }, minutes: '{n} 分钟',
    note: '计量组件是一块电表的一个通道（电表 + 通道）。表盘最大值决定读数下降是否为翻转。',
    columns: { channel: '通道', type: '计量类型', uom: '单位', kind: '类型', interval: '时段', dialMax: '表盘最大值' },
  },
  acc: { title: '账户', subtitle: '与服务点关联的客户账户。', new: '新建账户', edit: '编辑账户 {no}', saved: '账户已保存', masked: '您的角色无法查看客户信息。' },
  imp: {
    title: '导入', subtitle: '通过 CSV 或 Excel 批量导入主数据。重复导入相同行不会改变数据；错误行会被报告。',
    type: '导入类型', types: { ACCOUNT: '账户', SERVICE_POINT: '服务点', DEVICE: '电表', INSTALL: '安装记录' },
    file: '文件（CSV 或 XLSX）', run: '导入', template: '模板', result: '{job} 的结果', errors: '错误行', none: '没有错误。',
    history: '导入历史', noPermission: '运行导入需要导入权限。',
    columns: { job: '任务', type: '类型', file: '文件', status: '状态', total: '行数', created: '新建', updated: '更新', unchanged: '未变', failed: '失败', by: '操作人', at: '时间', row: '行', field: '字段', message: '消息' },
  },
};

const es = {
  list: { total: '{n} filas', page: 'Página {page} de {pages}', previous: 'Página anterior', next: 'Página siguiente', text: 'Buscar', all: 'Todos', loadFailed: 'No se pudo cargar la lista.' },
  service: { E: 'Electricidad', W: 'Agua', all: 'Todos los servicios' },
  common: { edit: 'Editar', new: 'Nuevo', yes: 'Sí', no: 'No', optional: 'opcional', required: 'Obligatorio.' },
  field: {
    meterNo: 'Medidor', serialNo: 'Número de serie', configCode: 'Configuración', manufacturer: 'Fabricante', model: 'Modelo', firmware: 'Firmware',
    status: 'Estado', serviceType: 'Servicio', spNo: 'Punto de servicio', accountNo: 'Cuenta', customerName: 'Cliente', addressLine: 'Dirección',
    districtCode: 'Distrito', tariffCode: 'Tarifa', premiseClass: 'Tipo de inmueble', latitude: 'Latitud', longitude: 'Longitud', d1: 'Datos D-1',
    source: 'Origen', currentMeter: 'Medidor actual', commissioned: 'Puesta en servicio', phone: 'Teléfono', email: 'Correo', customerClass: 'Tipo de cliente',
  },
  statusLabel: {
    IN_STOCK: 'En almacén', INSTALLED: 'Instalado', REMOVED: 'Retirado', FAULTY: 'Averiado', RETIRED: 'Dado de baja',
    PENDING_INSTALL: 'Pendiente de instalación', ACTIVE: 'Activo', INACTIVE: 'Inactivo', CLOSED: 'Cerrado',
    FINAL: 'Final', PENDING: 'Retenido', MISSING: 'Faltante', REJECTED: 'Rechazado', OPEN: 'Abierto', ASSIGNED: 'Asignado', IN_PROGRESS: 'En curso', RESOLVED: 'Resuelto', WAIVED: 'Dispensado',
    DONE: 'Completado', PARTIAL: 'Importado en parte', FAILED: 'Fallido', RUNNING: 'En ejecución',
  },
  premise: { R: 'Residencial', C: 'Comercial', I: 'Industrial', G: 'Gobierno' },
  meters: {
    title: 'Medidores', subtitle: 'Medidores de electricidad y agua, su configuración e instalación. El estado sigue a las instalaciones.',
    new: 'Nuevo medidor', edit: 'Editar medidor {no}', saved: 'Medidor guardado', newStatusHint: 'Un medidor pasa a Instalado solo al registrar una instalación.',
    configLocked: 'La configuración no puede cambiar tras la creación (determina los componentes de medición).',
  },
  meter360: {
    chart: 'Últimos 30 días, color según la peor calidad', channels: 'Componentes de medición', installs: 'Historial de instalaciones', recent: 'Mediciones recientes',
    exceptions: 'Excepciones', install: 'Instalar', remove: 'Retirar', exchange: 'Cambiar', notFound: 'No se encontró el medidor {no}.', noData: 'Sin datos',
    quality: { V: 'Validado', E: 'Estimado', D: 'Editado', R: 'Rechazado', P: 'Retenido', M: 'Sin datos' },
    columns: { code: 'Componente', channel: 'Canal', uom: 'Unidad', kind: 'Tipo', interval: 'Intervalo', dialMax: 'Máximo del registro', date: 'Fecha', total: 'Total', version: 'Versión', rule: 'Regla', message: 'Mensaje' },
  },
  sp: {
    title: 'Puntos de servicio', subtitle: 'Lugares de suministro con distrito, tarifa y cuenta. Los datos del cliente requieren el permiso de datos personales.',
    new: 'Nuevo punto de servicio', edit: 'Editar punto de servicio {no}', saved: 'Punto de servicio guardado', masked: 'El nombre y la dirección del cliente están ocultos para su rol.',
    installedActive: 'Un punto de servicio con medidor instalado debe seguir Activo.',
  },
  sp360: {
    chart: 'Últimos 40 días a través de cambios de medidor', exchangeMarker: 'Cambio', onDate: 'Medidor en una fecha', onDateNone: 'No había medidor instalado en esa fecha.',
    onDateResult: '{meter} (instalado el {from})', usage: 'Transacciones de consumo', calculate: 'Calcular consumo', installMeter: 'Instalar un medidor', notFound: 'No se encontró el punto de servicio {no}.',
  },
  inst: {
    title: 'Instalaciones', subtitle: 'Instalaciones, retiros y cambios con fechas de vigencia. Cada día usa el medidor instalado ese día.',
    record: 'Registrar evento', lookup: '¿Qué medidor estaba en un punto de servicio en una fecha?', lookupFind: 'Buscar', lookupResult: '{meter} estuvo instalado desde el {from}{to}.', lookupNone: 'No había medidor instalado en esa fecha.',
    until: ' hasta el {to}', state: { all: 'Todos los eventos', current: 'Vigentes', ended: 'Finalizados', INSTALL: 'Instalaciones', EXCHANGE: 'Cambios' },
    columns: { event: 'Evento', meter: 'Medidor', sp: 'Punto de servicio', from: 'Desde', to: 'Hasta', startRead: 'Lectura inicial', endRead: 'Lectura final', replaced: 'Medidor sustituido', reason: 'Motivo', by: 'Por' },
    event: { INSTALL: 'Instalación', EXCHANGE: 'Cambio', REMOVE: 'Retiro' },
  },
  instForm: {
    title: 'Registrar evento de instalación', mode: 'Evento', date: 'Fecha y hora de vigencia', newMeter: 'Medidor nuevo', startRead: 'Lectura inicial', endRead: 'Lectura final',
    oldEndRead: 'Lectura final del medidor anterior', newStartRead: 'Lectura inicial del medidor nuevo', reason: 'Motivo', dateFuture: 'La fecha no puede ser posterior a la fecha de negocio.',
    saved: 'Evento de instalación registrado', reprocessPrompt: 'Hay {n} mensaje(s) con error del medidor {meter}. ¿Reprocesarlos ahora?', reprocessed: '{n} mensaje(s) en cola para reprocesar',
    reprocessNoPerm: 'Hay {n} mensaje(s) con error del medidor {meter}; pida a un operador de integración que los reprocese.', notInstalled: 'Este medidor no tiene una instalación abierta.',
  },
  cfg: {
    title: 'Configuraciones', subtitle: 'Las configuraciones de dispositivo definen los canales, unidades e intervalo de un medidor.',
    meters: '{n} medidores', components: '{n} componentes de medición', kind: { I: 'Intervalos', S: 'Registro' }, minutes: '{n} min',
    note: 'Un componente de medición es un canal de un medidor (medidor + canal). El máximo del registro decide cuándo un descenso es una vuelta a cero.',
    columns: { channel: 'Canal', type: 'Medición', uom: 'Unidad', kind: 'Tipo', interval: 'Intervalo', dialMax: 'Máximo del registro' },
  },
  acc: { title: 'Cuentas', subtitle: 'Cuentas de clientes vinculadas a puntos de servicio.', new: 'Nueva cuenta', edit: 'Editar cuenta {no}', saved: 'Cuenta guardada', masked: 'Los datos del cliente están ocultos para su rol.' },
  imp: {
    title: 'Importaciones', subtitle: 'Datos maestros masivos desde CSV o Excel. Reimportar las mismas filas no cambia nada; se informan las filas con errores.',
    type: 'Tipo de importación', types: { ACCOUNT: 'Cuentas', SERVICE_POINT: 'Puntos de servicio', DEVICE: 'Medidores', INSTALL: 'Instalaciones' },
    file: 'Archivo (CSV o XLSX)', run: 'Importar', template: 'Plantilla', result: 'Resultado de {job}', errors: 'Filas con errores', none: 'Sin errores.',
    history: 'Historial de importaciones', noPermission: 'Ejecutar importaciones requiere el permiso de importación.',
    columns: { job: 'Tarea', type: 'Tipo', file: 'Archivo', status: 'Estado', total: 'Filas', created: 'Creadas', updated: 'Actualizadas', unchanged: 'Sin cambios', failed: 'Fallidas', by: 'Por', at: 'Fecha', row: 'Fila', field: 'Campo', message: 'Mensaje' },
  },
};

const ur = {
  list: { total: '{n} قطاریں', page: 'صفحہ {page} از {pages}', previous: 'پچھلا صفحہ', next: 'اگلا صفحہ', text: 'تلاش', all: 'تمام', loadFailed: 'فہرست لوڈ نہیں ہو سکی۔' },
  service: { E: 'بجلی', W: 'پانی', all: 'تمام خدمات' },
  common: { edit: 'ترمیم', new: 'نیا', yes: 'ہاں', no: 'نہیں', optional: 'اختیاری', required: 'لازمی۔' },
  field: {
    meterNo: 'میٹر', serialNo: 'سیریل نمبر', configCode: 'کنفیگریشن', manufacturer: 'صانع', model: 'ماڈل', firmware: 'فرم ویئر',
    status: 'حالت', serviceType: 'خدمت', spNo: 'سروس پوائنٹ', accountNo: 'اکاؤنٹ', customerName: 'صارف', addressLine: 'پتہ',
    districtCode: 'ضلع', tariffCode: 'ٹیرف', premiseClass: 'عمارت کی قسم', latitude: 'عرض بلد', longitude: 'طول بلد', d1: 'گزشتہ دن کا ڈیٹا',
    source: 'ماخذ', currentMeter: 'موجودہ میٹر', commissioned: 'فعال ہونے کی تاریخ', phone: 'فون', email: 'ای میل', customerClass: 'صارف کی قسم',
  },
  statusLabel: {
    IN_STOCK: 'اسٹاک میں', INSTALLED: 'نصب', REMOVED: 'اتارا گیا', FAULTY: 'خراب', RETIRED: 'ریٹائرڈ',
    PENDING_INSTALL: 'تنصیب کا منتظر', ACTIVE: 'فعال', INACTIVE: 'غیر فعال', CLOSED: 'بند',
    FINAL: 'حتمی', PENDING: 'روکا گیا', MISSING: 'غائب', REJECTED: 'مسترد', OPEN: 'کھلا', ASSIGNED: 'تفویض شدہ', IN_PROGRESS: 'جاری', RESOLVED: 'حل شدہ', WAIVED: 'معاف',
    DONE: 'مکمل', PARTIAL: 'جزوی درآمد', FAILED: 'ناکام', RUNNING: 'جاری',
  },
  premise: { R: 'رہائشی', C: 'تجارتی', I: 'صنعتی', G: 'سرکاری' },
  meters: {
    title: 'میٹر', subtitle: 'بجلی اور پانی کے میٹر، ان کی کنفیگریشن اور تنصیب۔ حالت تنصیبات کے مطابق بدلتی ہے۔',
    new: 'نیا میٹر', edit: 'میٹر {no} میں ترمیم', saved: 'میٹر محفوظ ہو گیا', newStatusHint: 'میٹر صرف تنصیب درج کرنے سے نصب ہوتا ہے۔',
    configLocked: 'بننے کے بعد کنفیگریشن تبدیل نہیں ہو سکتی (یہ پیمائشی اجزاء طے کرتی ہے)۔',
  },
  meter360: {
    chart: 'آخری 30 دن، بدترین معیار کے مطابق رنگ', channels: 'پیمائشی اجزاء', installs: 'تنصیبات کی تاریخ', recent: 'حالیہ پیمائشیں',
    exceptions: 'استثنا', install: 'نصب کریں', remove: 'اتاریں', exchange: 'تبدیل کریں', notFound: 'میٹر {no} نہیں ملا۔', noData: 'کوئی ڈیٹا نہیں',
    quality: { V: 'تصدیق شدہ', E: 'تخمینی', D: 'ترمیم شدہ', R: 'مسترد', P: 'روکا گیا', M: 'کوئی ڈیٹا نہیں' },
    columns: { code: 'جزو', channel: 'چینل', uom: 'اکائی', kind: 'قسم', interval: 'وقفہ', dialMax: 'ڈائل کی حد', date: 'تاریخ', total: 'کل', version: 'ورژن', rule: 'قاعدہ', message: 'پیغام' },
  },
  sp: {
    title: 'سروس پوائنٹس', subtitle: 'ضلع، ٹیرف اور اکاؤنٹ کے ساتھ فراہمی کے مقامات۔ صارف کی تفصیلات کے لیے ذاتی ڈیٹا کی اجازت درکار ہے۔',
    new: 'نیا سروس پوائنٹ', edit: 'سروس پوائنٹ {no} میں ترمیم', saved: 'سروس پوائنٹ محفوظ ہو گیا', masked: 'آپ کے کردار کے لیے صارف کا نام اور پتہ چھپا ہوا ہے۔',
    installedActive: 'جس سروس پوائنٹ پر میٹر نصب ہو اسے فعال رہنا چاہیے۔',
  },
  sp360: {
    chart: 'میٹر کی تبدیلیوں سمیت آخری 40 دن', exchangeMarker: 'تبدیلی', onDate: 'کسی تاریخ پر میٹر', onDateNone: 'اس تاریخ کو کوئی میٹر نصب نہیں تھا۔',
    onDateResult: '{meter} ({from} سے نصب)', usage: 'استعمال کے لین دین', calculate: 'استعمال کا حساب', installMeter: 'میٹر نصب کریں', notFound: 'سروس پوائنٹ {no} نہیں ملا۔',
  },
  inst: {
    title: 'تنصیبات', subtitle: 'مؤثر تاریخوں کے ساتھ تنصیب، اتارنے اور تبدیلی کے واقعات۔ ہر دن اسی دن نصب میٹر استعمال ہوتا ہے۔',
    record: 'واقعہ درج کریں', lookup: 'کسی تاریخ کو سروس پوائنٹ پر کون سا میٹر تھا؟', lookupFind: 'تلاش', lookupResult: '{meter} {from} سے نصب تھا{to}۔', lookupNone: 'اس تاریخ کو کوئی میٹر نصب نہیں تھا۔',
    until: ' {to} تک', state: { all: 'تمام واقعات', current: 'موجودہ', ended: 'ختم شدہ', INSTALL: 'تنصیبات', EXCHANGE: 'تبدیلیاں' },
    columns: { event: 'واقعہ', meter: 'میٹر', sp: 'سروس پوائنٹ', from: 'سے', to: 'تک', startRead: 'ابتدائی ریڈنگ', endRead: 'آخری ریڈنگ', replaced: 'تبدیل شدہ میٹر', reason: 'وجہ', by: 'از' },
    event: { INSTALL: 'تنصیب', EXCHANGE: 'تبدیلی', REMOVE: 'اتارنا' },
  },
  instForm: {
    title: 'تنصیب کا واقعہ درج کریں', mode: 'واقعہ', date: 'مؤثر تاریخ اور وقت', newMeter: 'نیا میٹر', startRead: 'ابتدائی ریڈنگ', endRead: 'آخری ریڈنگ',
    oldEndRead: 'پرانے میٹر کی آخری ریڈنگ', newStartRead: 'نئے میٹر کی ابتدائی ریڈنگ', reason: 'وجہ', dateFuture: 'تاریخ کاروباری تاریخ کے بعد نہیں ہو سکتی۔',
    saved: 'تنصیب کا واقعہ درج ہو گیا', reprocessPrompt: 'میٹر {meter} کے {n} پیغامات میں غلطی ہے۔ کیا ابھی دوبارہ پروسیس کریں؟', reprocessed: '{n} پیغامات دوبارہ پروسیسنگ کے لیے قطار میں',
    reprocessNoPerm: 'میٹر {meter} کے {n} پیغامات میں غلطی ہے؛ انٹیگریشن آپریٹر سے دوبارہ پروسیس کروائیں۔', notInstalled: 'اس میٹر کی کوئی کھلی تنصیب نہیں۔',
  },
  cfg: {
    title: 'کنفیگریشنز', subtitle: 'ڈیوائس کنفیگریشن میٹر کے چینل، اکائیاں اور وقفے کی لمبائی طے کرتی ہے۔',
    meters: '{n} میٹر', components: '{n} پیمائشی اجزاء', kind: { I: 'وقفے', S: 'رجسٹر' }, minutes: '{n} منٹ',
    note: 'پیمائشی جزو ایک میٹر کا ایک چینل ہے (میٹر + چینل)۔ رجسٹر کی ڈائل حد طے کرتی ہے کہ کمی کب رول اوور ہے۔',
    columns: { channel: 'چینل', type: 'پیمائش', uom: 'اکائی', kind: 'قسم', interval: 'وقفہ', dialMax: 'ڈائل کی حد' },
  },
  acc: { title: 'اکاؤنٹس', subtitle: 'سروس پوائنٹس سے منسلک صارف اکاؤنٹس۔', new: 'نیا اکاؤنٹ', edit: 'اکاؤنٹ {no} میں ترمیم', saved: 'اکاؤنٹ محفوظ ہو گیا', masked: 'آپ کے کردار کے لیے صارف کی تفصیلات چھپی ہوئی ہیں۔' },
  imp: {
    title: 'درآمدات', subtitle: 'CSV یا Excel سے بنیادی ڈیٹا کی بڑی مقدار۔ وہی قطاریں دوبارہ درآمد کرنے سے کچھ نہیں بدلتا؛ غلط قطاروں کی اطلاع دی جاتی ہے۔',
    type: 'درآمد کی قسم', types: { ACCOUNT: 'اکاؤنٹس', SERVICE_POINT: 'سروس پوائنٹس', DEVICE: 'میٹر', INSTALL: 'تنصیبات' },
    file: 'فائل (CSV یا XLSX)', run: 'درآمد کریں', template: 'سانچہ', result: '{job} کا نتیجہ', errors: 'غلط قطاریں', none: 'کوئی غلطی نہیں۔',
    history: 'درآمدات کی تاریخ', noPermission: 'درآمد چلانے کے لیے درآمد کی اجازت درکار ہے۔',
    columns: { job: 'کام', type: 'قسم', file: 'فائل', status: 'حالت', total: 'قطاریں', created: 'نئی', updated: 'تازہ', unchanged: 'بلا تبدیلی', failed: 'ناکام', by: 'از', at: 'وقت', row: 'قطار', field: 'خانہ', message: 'پیغام' },
  },
};

export default { en, ar, fr, 'zh-Hans': zh, es, ur };
