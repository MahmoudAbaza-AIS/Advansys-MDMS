// Sign-in modes (decision 22) and small shell additions. English source; other locales need native review.
export default {
  en: {
    auth: {
      sso: 'Sign in with single sign-on', ssoHint: 'You will be redirected to your organisation’s identity provider.',
      demoMode: 'Demo mode: no sign-in is required. Never enabled in production.', continue: 'Continue',
      callbackWorking: 'Completing sign-in…', callbackFailed: 'Sign-in could not be completed.', backToSignIn: 'Back to sign-in',
      demoHint: 'Mock API: demo accounts ops, dqa, bil, int, aud, adm — password Password1!',
      demoSeedHint: 'Demo installation: use an account created by the demo seed.',
    },
    dashboard: { feed: { late: 'late' } },
  },
  ar: {
    auth: {
      sso: 'تسجيل الدخول الموحد', ssoHint: 'ستتم إعادة توجيهك إلى مزوّد الهوية في مؤسستك.',
      demoMode: 'وضع العرض: لا يلزم تسجيل الدخول. لا يُفعَّل أبدًا في بيئة الإنتاج.', continue: 'متابعة',
      callbackWorking: 'جارٍ إكمال تسجيل الدخول…', callbackFailed: 'تعذّر إكمال تسجيل الدخول.', backToSignIn: 'العودة إلى تسجيل الدخول',
      demoHint: 'واجهة وهمية: حسابات العرض ops وdqa وbil وint وaud وadm — كلمة المرور Password1!',
      demoSeedHint: 'تثبيت للعرض: استخدم حسابًا أنشأته بيانات العرض.',
    },
    dashboard: { feed: { late: 'متأخرة' } },
  },
  fr: {
    auth: {
      sso: 'Se connecter avec l’authentification unique', ssoHint: 'Vous allez être redirigé vers le fournisseur d’identité de votre organisation.',
      demoMode: 'Mode démo : aucune connexion requise. Jamais activé en production.', continue: 'Continuer',
      callbackWorking: 'Finalisation de la connexion…', callbackFailed: 'La connexion n’a pas pu aboutir.', backToSignIn: 'Retour à la connexion',
      demoHint: 'API fictive : comptes de démo ops, dqa, bil, int, aud, adm — mot de passe Password1!',
      demoSeedHint: 'Installation de démo : utilisez un compte créé par le jeu de données de démo.',
    },
    dashboard: { feed: { late: 'en retard' } },
  },
  'zh-Hans': {
    auth: {
      sso: '使用单点登录', ssoHint: '您将被重定向到组织的身份提供方。',
      demoMode: '演示模式：无需登录。生产环境中永不启用。', continue: '继续',
      callbackWorking: '正在完成登录…', callbackFailed: '无法完成登录。', backToSignIn: '返回登录',
      demoHint: '模拟 API：演示账户 ops、dqa、bil、int、aud、adm — 密码 Password1!',
      demoSeedHint: '演示安装：请使用演示数据创建的账户。',
    },
    dashboard: { feed: { late: '延迟' } },
  },
  es: {
    auth: {
      sso: 'Iniciar sesión con inicio de sesión único', ssoHint: 'Se le redirigirá al proveedor de identidad de su organización.',
      demoMode: 'Modo demostración: no se requiere iniciar sesión. Nunca se habilita en producción.', continue: 'Continuar',
      callbackWorking: 'Completando el inicio de sesión…', callbackFailed: 'No se pudo completar el inicio de sesión.', backToSignIn: 'Volver al inicio de sesión',
      demoHint: 'API simulada: cuentas de demostración ops, dqa, bil, int, aud, adm — contraseña Password1!',
      demoSeedHint: 'Instalación de demostración: use una cuenta creada por los datos de demostración.',
    },
    dashboard: { feed: { late: 'tardío' } },
  },
  ur: {
    auth: {
      sso: 'سنگل سائن آن سے داخل ہوں', ssoHint: 'آپ کو آپ کی تنظیم کے شناختی فراہم کنندہ کی طرف بھیجا جائے گا۔',
      demoMode: 'ڈیمو موڈ: سائن ان کی ضرورت نہیں۔ پروڈکشن میں کبھی فعال نہیں ہوتا۔', continue: 'جاری رکھیں',
      callbackWorking: 'سائن ان مکمل ہو رہا ہے…', callbackFailed: 'سائن ان مکمل نہیں ہو سکا۔', backToSignIn: 'سائن ان پر واپس جائیں',
      demoHint: 'فرضی API: ڈیمو اکاؤنٹس ops، dqa، bil، int، aud، adm — پاس ورڈ Password1!',
      demoSeedHint: 'ڈیمو تنصیب: ڈیمو ڈیٹا سے بنایا گیا اکاؤنٹ استعمال کریں۔',
    },
    dashboard: { feed: { late: 'تاخیر سے' } },
  },
};
