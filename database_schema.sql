-- BC_RPS MySQL Database Reference Schema
-- Database: bc_rps_db (Port 3306)

CREATE DATABASE IF NOT EXISTS `bc_rps_db`
  CHARACTER SET utf8mb4
  COLLATE utf8mb4_unicode_ci;

USE `bc_rps_db`;

CREATE TABLE IF NOT EXISTS `machine_status` (
  `id` TINYINT NOT NULL PRIMARY KEY,
  `state` ENUM('RUNNING', 'IDLE', 'E-STOP', 'DISCONNECTED') NOT NULL DEFAULT 'DISCONNECTED',
  `com_port` VARCHAR(32) NULL,
  `baud_rate` INT NOT NULL DEFAULT 115200,
  `remote_control_enabled` TINYINT(1) NOT NULL DEFAULT 1,
  `last_command` VARCHAR(64) NULL,
  `last_sync_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

INSERT IGNORE INTO `machine_status`
  (`id`, `state`, `com_port`, `baud_rate`, `remote_control_enabled`, `last_command`, `last_sync_at`)
VALUES
  (1, 'DISCONNECTED', NULL, 115200, 1, NULL, NOW());

CREATE TABLE IF NOT EXISTS `machine_logs` (
  `id` BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
  `direction` ENUM('TX', 'RX', 'SYS') NOT NULL,
  `event_type` ENUM('CMD', 'SCAN', 'LOG', 'ERR') NOT NULL,
  `severity` ENUM('INFO', 'WARNING', 'CRITICAL') NOT NULL DEFAULT 'INFO',
  `payload` TEXT NOT NULL,
  `message` TEXT NOT NULL,
  `is_acked` TINYINT(1) NOT NULL DEFAULT 0,
  `acked_at` DATETIME NULL,
  `created_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  INDEX `idx_machine_logs_created_at` (`created_at`),
  INDEX `idx_machine_logs_event_ack` (`event_type`, `is_acked`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `parcels` (
  `id` BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
  `barcode_data` VARCHAR(128) NOT NULL,
  `target_gate` VARCHAR(32) NOT NULL,
  `region` VARCHAR(64) NOT NULL,
  `created_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  INDEX `idx_parcels_barcode` (`barcode_data`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `sorting_logs` (
  `id` BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
  `parcel_id` BIGINT NULL,
  `barcode_data` VARCHAR(128) NOT NULL,
  `gate_assigned` VARCHAR(32) NULL,
  `status` ENUM('Sorted', 'Rejected') NOT NULL,
  `created_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  INDEX `idx_sorting_logs_parcel_id` (`parcel_id`),
  INDEX `idx_sorting_logs_created_at` (`created_at`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
